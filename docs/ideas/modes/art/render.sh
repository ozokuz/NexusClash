#!/bin/bash
# render.sh models.py [name ...] : renders with at most two Blenders at once on this machine.
f=$(readlink -f "$1"); shift
while :; do for i in 1 2; do
  exec 9>"/tmp/nexusclash-blender-$i.lock"
  if flock -n 9; then
    blender -b -t 4 --factory-startup --python-exit-code 1 --python "$f" -- "$@" 2>&1 | grep -E "DONE|SIZE|MODEL|Error|error|Traceback|File |CPU render"
    exit "${PIPESTATUS[0]}"
  fi
done; sleep 2; done
