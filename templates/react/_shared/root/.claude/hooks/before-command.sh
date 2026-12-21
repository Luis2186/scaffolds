#!/usr/bin/env bash
# Runs before Claude runs a shell command. It refuses commands that destroy work no one can recover
# and commands that touch a .env file, whose secrets would then sit in the conversation.
# A command line can hold several commands (a && b; c | d, or several lines): each one is checked on its own.
. "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

command="$(json_value command)"
command="${command//\\n/$'\n'}"
command="${command//\\t/ }"

# One command per line: split at new lines, ;, &&, || and |.
segments="$(printf '%s\n' "$command" | sed -E 's/(&&|\|\||[;|&])/\
/g')"

# The words of a command, without quotes or the characters around a path in code, such as readFileSync('.env').
words() { printf '%s\n' "$1" | tr -s " \t\"'()=,<>{}\`" '\n' | grep -v '^$'; }

is_env_file() { printf '%s\n' "$1" | grep -qE '(^|/)\.env(\.[A-Za-z0-9_-]+)?$' && [[ "$1" != *.env.example ]]; }
is_outside() { printf '%s\n' "$1" | grep -qE '^(/|~|\$HOME|[A-Za-z]:[\\/])|(^|/)\.\.(/|$)'; }

while IFS= read -r segment; do
  segment="${segment#"${segment%%[![:space:]]*}"}"
  [ -n "$segment" ] || continue
  # A command can come after a wrapper (sudo -u x, env, nohup, xargs) or a variable (FOO=1): look at every word.
  all_words="$(words "$segment")"
  first="$(printf '%s\n' "$all_words" | head -n 1)"

  if printf '%s\n' "$all_words" | grep -qx git && printf '%s\n' "$all_words" | grep -qx push &&
    printf '%s\n' "$all_words" | grep -qE '^(-f|--force|--force-with-lease|--force-if-includes|\+.+)$|^--force-with-lease='; then
    block "Refused: a force push rewrites history others may have. Push normally, or ask the person to do it."
  fi

  if printf '%s\n' "$all_words" | grep -qx git && printf '%s\n' "$all_words" | grep -qx reset &&
    printf '%s\n' "$all_words" | grep -qx -- '--hard'; then
    block "Refused: 'git reset --hard' throws away uncommitted work. Use 'git stash' or ask the person first."
  fi

  # rm with both -r and -f, when one of its targets is outside the project: absolute, in the home folder, or above (..).
  # After xargs the targets come from the previous command, so every word of the line counts as a target.
  after_rm="$(printf '%s\n' "$all_words" | sed -n '/^\(.*\/\)\{0,1\}rm$/,$p' | sed -n '2,$p')"
  if [ -n "$after_rm" ]; then
    flags="$(printf '%s\n' "$after_rm" | grep -E '^-')"
    if printf '%s\n' "$flags" | grep -qE '^-[a-zA-Z]*r|^--recursive$' && printf '%s\n' "$flags" | grep -qE '^-[a-zA-Z]*f|^--force$'; then
      targets="$(printf '%s\n' "$after_rm" | grep -vE '^-')"
      printf '%s\n' "$all_words" | grep -qx xargs && targets="$(words "$command")"
      while IFS= read -r target; do
        is_outside "$target" && block "Refused: 'rm -rf $target' is outside the project. Delete only inside the project, with a relative path."
      done <<<"$targets"
    fi
  fi

  # Any use of a .env file. Creating one from the example (cp or mv with .env as the destination) is allowed.
  env_files=()
  while IFS= read -r word; do
    is_env_file "$word" && env_files+=("$word")
  done < <(words "$segment")
  if [ "${#env_files[@]}" -gt 0 ]; then
    last="$(words "$segment" | tail -n 1)"
    if ! { [[ "$first" == cp || "$first" == mv ]] && [ "${#env_files[@]}" = 1 ] && [ "${env_files[0]}" = "$last" ]; }; then
      block "Refused: the command uses ${env_files[0]}, and its secrets would end up in the conversation." \
        "Read .env.example to see the names, and ask the person for a value if you need one."
    fi
  fi
done <<<"$segments"

exit 0
