#!/bin/bash
# render.sh models.py [name ...] : renders with at most two Blenders at once on this machine.
command -v flock >/dev/null || { echo "render.sh needs flock" >&2; exit 1; }
f=$(readlink -f "$1"); shift
while :; do for i in 1 2; do
  exec 9>"/tmp/nexusclash-blender-$i.lock" || exit 1
  if flock -n 9; then
    blender -b -t 4 --factory-startup --python-exit-code 1 --python "$f" -- "$@" 2>&1 | grep -E "DONE|SIZE|MODEL|Error|error|Traceback|File |CPU render"
    exit "${PIPESTATUS[0]}"
  fi
done; sleep 2; done
