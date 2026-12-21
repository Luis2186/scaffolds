# Helpers shared by the hooks in this folder. Each hook reads the event Claude Code sends as JSON on stdin.
# Plain Bash and grep, so the hooks run in Git Bash on Windows and in the shell of macOS and Linux without jq.

input="$(cat)"

# Every value of a JSON string field, one per line, still escaped.
json_values() {
  printf '%s' "$input" | grep -oE "\"$1\"[[:space:]]*:[[:space:]]*\"([^\"\\\\]|\\\\.)*\"" |
    sed -E "s/^\"$1\"[[:space:]]*:[[:space:]]*\"//; s/\"\$//"
}

# The first value of a JSON string field, with \" and \\ unescaped.
json_value() {
  json_values "$1" | head -n 1 | sed -E 's/\\"/"/g; s/\\\\/\\/g'
}

# A path from the event, with forward slashes: on Windows it arrives as D:\\project\\file.
json_path() {
  json_values "$1" | head -n 1 | sed -E 's/\\\\/\//g'
}

# Stops the tool call and tells Claude why. Exit code 2 sends stderr to Claude.
block() {
  printf '%s\n' "$@" >&2
  exit 2
}
