#!/bin/bash
# runall.sh model... : renders the named models, one Blender per Faction, four at a time
P=$(dirname "$(readlink -f "$0")")
printf '%s\n' "$@" | awk -F_ '{a[$1]=a[$1]" "$0} END{for(k in a) print k a[k]}' | xargs -P4 -d'\n' -I{} bash -c 'set -- {}; f=$1; shift; blender -b -t 4 --factory-startup --python '"$P"'/build_models.py -- "$@" > '"$P"'/logs2/$f.log 2>&1 || echo FAIL $f'
