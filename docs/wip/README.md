# Work in progress kept as patches

`motion-turn-of-year-count-glide-loading.patch`: the half of review item 9 (motion) that was built but not yet checked
well enough to ship (2026-11-29). It holds the turn of the year (End Year presses in, the hourglass turns, a light sweeps the top
bar, the map dims, the year numeral rolls over; a click or key skips it), figures that count to their new value (an overlay over
the true text), fleets that glide along their lanes (js/space.js), a loading screen before the map (LoadingScreen.razor,
css/loading.css) and tools/browser/motion.js. Apply it on top of the branch with `git apply`, then run motion.js, keys.js,
answers.js, sizes.js and offline.js on a quiet machine: under heavy load some of its timing checks were flaky.
