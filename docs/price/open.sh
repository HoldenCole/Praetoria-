#!/bin/bash
# open.sh <rater> <letter>: opens build <letter> in that rater's browser (closing the one before)
declare -A P=([strategy]=9301 [story]=9302 [war]=9303 [casual]=9304); declare -A L=([A]=8201 [B]=8202 [C]=8203 [D]=8204 [E]=8205 [F]=8206)
p=${P[$1]}; curl -s -m 10 -d quit http://127.0.0.1:$p >/dev/null 2>&1; sleep 1
cd /tmp/claude-0/price/kit; (setsid nohup nice node d.js $p "http://localhost:${L[$2]}/" /tmp/claude-0/price/raters/$1/$2 > /tmp/claude-0/price/raters/$1-$2.log 2>&1 &)
for i in $(seq 90); do curl -s -m 30 -d 'return "up"' http://127.0.0.1:$p 2>/dev/null | grep -q up && { echo "build $2 is open"; exit 0; }; sleep 1; done; echo "did not open"; exit 1
