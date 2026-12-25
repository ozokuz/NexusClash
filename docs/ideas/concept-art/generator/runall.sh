#!/bin/bash
# runall.sh model... : renders the named models, one Blender per Faction, four at a time.
# Pictures go to renders/, Blender files to out/, logs to logs2/. Fails if any Blender fails.
set -o pipefail
P=$(dirname "$(readlink -f "$0")")
mkdir -p "$P/logs2"
printf '%s\n' "$@" | awk -F_ '{a[$1]=a[$1]" "$0} END{for(k in a) print k a[k]}' | xargs -P4 -d'\n' -I{} bash -c 'set -- {}; f=$1; shift; blender -b -t 4 --factory-startup --python-exit-code 1 --python "'"$P"'/build_models.py" -- "$@" > "'"$P"'/logs2/$f.log" 2>&1 || { echo "FAIL $f, see logs2/$f.log"; exit 1; }'
