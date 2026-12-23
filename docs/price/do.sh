#!/bin/bash
# do.sh <rater> 'async js': run it in that rater's browser and print what it returns
declare -A P=([strategy]=9301 [story]=9302 [war]=9303 [casual]=9304); curl -s -m 170 --data-binary "$2" http://127.0.0.1:${P[$1]}
