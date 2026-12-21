#!/usr/bin/env bash
# Runs before Claude reads a file. A .env file holds secrets: reading it would put them in the conversation.
. "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

path="$(json_path file_path)"
name="${path##*/}"

case "$name" in
  .env.example) ;;
  .env | .env.*)
    block "Refused: $name holds secrets. Read .env.example to see the names, and ask the person for a value if you need one." ;;
esac

exit 0
