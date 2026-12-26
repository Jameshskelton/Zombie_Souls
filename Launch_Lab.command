#!/bin/zsh -f
set -eu
cd "${0:A:h}"
editor="${UNITY_EDITOR:-}"
if [[ -z "$editor" ]]; then
  roots=(/Applications/Unity/Hub/Editor "$HOME/Applications/Unity/Hub/Editor")
  target=$(awk '/^m_EditorVersion:/ {print $2; exit}' ProjectSettings/ProjectVersion.txt)
  # Prefer the exact editor, then a matching release line, then another Unity 6.
  for version in "$target" "${target%.*}.*" '6000.*'; do
    for root in "${roots[@]}"; do
      candidates=("$root"/${~version}/Unity.app/Contents/MacOS/Unity(Nn-*))
      if (( ${#candidates} )); then
        editor="$candidates[-1]"
        break 2
      fi
    done
  done
  if [[ -z "$editor" ]]; then
    pending=("$HOME/Library/Application Support/UnityHub/downloads"/Unity-6000.*.pkg.download(Nom))
    if (( ${#pending} )); then
      echo "Unity Hub has an unfinished editor download: ${pending[1]:t}"
      echo "Check Unity Hub → Installs. Once installation finishes, run this launcher again."
    else
      echo "No Unity 6 editor found. Check Unity Hub → Installs."
      echo "Custom location? Set UNITY_EDITOR to the full Unity.app/Contents/MacOS/Unity path."
    fi
    exit 1
  fi
  if [[ "${editor:h:h:h:h:t}" != "${target%.*}".* ]]; then
    echo "Project targets $target. Unity may ask to upgrade it for ${editor:h:h:h:h:t}."
  fi
fi
if [[ ! -x "$editor" || -d "$editor" ]]; then
  echo "Invalid UNITY_EDITOR executable: $editor"
  exit 1
fi
echo "Starting $editor with project $PWD"
exec "$editor" -projectPath "$PWD" -executeMethod LastBlock.Editor.LabSetup.Setup
