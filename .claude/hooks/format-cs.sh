#!/bin/bash
# PostToolUse: formats a C# file just written, within the project that owns it, so .editorconfig's
# style rules apply as well as whitespace. Generated migrations are left alone by .editorconfig.
file=$(jq -r '.tool_response.filePath // .tool_input.file_path // empty')
[[ "$file" == *.cs && -f "$file" ]] || exit 0

root="${CLAUDE_PROJECT_DIR:-$(git -C "$(dirname "$file")" rev-parse --show-toplevel)}"
dir=$(dirname "$file")
while [[ "$dir" == "$root"* && -z $(compgen -G "$dir/*.csproj") ]]; do dir=$(dirname "$dir"); done
project=$(compgen -G "$dir/*.csproj" | head -1)
[[ -n "$project" ]] || exit 0

# --include matches paths relative to the working directory
cd "$root" && dotnet format "$(realpath --relative-to="$root" "$project")" --include "$(realpath --relative-to="$root" "$file")"
