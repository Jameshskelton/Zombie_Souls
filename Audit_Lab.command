#!/bin/zsh -f
set -eu
unsetopt BG_NICE
cd "${0:A:h}"
version=$(awk '/^m_EditorVersion:/ {print $2;exit}' ProjectSettings/ProjectVersion.txt)
editor="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
[[ -x "$editor" ]] || { echo "Set UNITY_EDITOR to the executable for $version"; exit 1; }
mkdir -p Logs
out=$(mktemp -d "$PWD/Logs/Audit.XXXXXX")
echo "Logs and results: $out"

run_stage() {
  local label="$1" log="$2" rc=0
  shift 2
  echo "$label"
  (
    start=$SECONDS
    while sleep 5; do
      info="waiting for log output"
      if [[ -s "$log" ]]; then
        count=$(grep -c "Loaded scene 'Assets/Game/Scenes/CombatLab.unity'" "$log" || true)
        info="log $(wc -c < "$log" | tr -d ' ') bytes · $count lab loads"
      fi
      echo "  $((SECONDS-start))s · $info"
    done
  ) &
  local watcher=$!
  "$editor" -batchmode -nographics -projectPath "$PWD" "$@" -logFile "$log" || rc=$?
  kill "$watcher" 2>/dev/null || true
  wait "$watcher" 2>/dev/null || true
  if (( rc != 0 )) && [[ ! -s "$out/results.xml" ]]; then
    echo "Unity exited with code $rc. Check $log"
    tail -20 "$log" 2>/dev/null || true
  fi
  return "$rc"
}
run_stage "[1/2] Preparing CombatLab..." "$out/setup.log" -executeMethod LastBlock.Editor.LabSetup.Setup -quit
grep -q 'CombatLab wiring and vitals checks passed' "$out/setup.log" || { echo "Setup did not finish"; exit 1; }
rc=0
run_stage "[2/2] Setup passed. Running Play Mode tests..." "$out/play.log" -runTests -testPlatform PlayMode \
  -assemblyNames LastBlock.Tests.PlayMode -testResults "$out/results.xml" || rc=$?
[[ -s "$out/results.xml" ]] || { echo "No test report. Check $out/play.log"; exit 1; }
expected=$(grep -hE '^ +\[(Unity)?Test\]' Assets/Game/Tests/PlayMode/*.cs | wc -l | tr -d ' ')
python3 - "$out/results.xml" "$expected" <<'PYREPORT'
import sys, xml.etree.ElementTree as ET
root=ET.parse(sys.argv[1]).getroot()
print(f"{root.get('passed')}/{root.get('total')} passed · {root.get('failed')} failed · {root.get('skipped')} skipped")
for case in root.iter('test-case'):
    if case.get('result') != 'Passed':
        print("  ",case.get('name'),"—"," ".join(case.findtext('failure/message','').split())[:220])
if int(root.get('passed'))!=int(sys.argv[2]) or root.get('result')!='Passed':
    print("Audit incomplete. Expected",sys.argv[2],"passing tests.")
    sys.exit(1)
PYREPORT
exit "$rc"
