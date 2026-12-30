#!/bin/bash
# Usage: run.sh echo-canceller.dll models-folder. Four processes, about a minute.
out=$(mktemp -d); for i in 0 1 2 3; do dotnet "$1" "$2" $i 4 > $out/$i & done; wait; cat $out/? > $out/all
grep -vE "^(ALONE|OVER)" $out/all | sort -u
awk -F'|' '/^ALONE/{n[$2]++;a[$2]+=$4;b[$2]+=$5;c[$2]+=$6;d[$2]+=$7}/^OVER/{k[$2]++;p[$2]+=$4;q[$2]+=$5}
END{for(g in n)printf "RESULT echo x%s: own words heard %d now, %d new; echo cut %.1f dB now, %.1f dB new; interruptions of %d understood: %d now, %d new\n",g,a[g],b[g],c[g]/n[g],d[g]/n[g],k[g],p[g],q[g]}' $out/all | sort
