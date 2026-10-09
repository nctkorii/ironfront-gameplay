# Browser scenarios

Drive the real game in headless Chromium through the same mouse and keyboard input a player uses.

```sh
cd iron-front && npx vite --port 5173 --host 127.0.0.1 &   # the dev build (exposes __store/__focusPx/__act for tests)
cd tools/browser-tests && npm i playwright && node armyui.mjs
```

`start.mjs` starts a campaign as Germany; `armyui.mjs` checks army interaction: selecting armies, towns and land
independently, ctrl-click and shift-drag multi-selection, Esc, the order cursor and hover preview, right-click
orders, shift+right-click waypoints and their markers, Z to stop, the formation menu and the posture buttons.
The engine-level army scenarios run without a browser: `dotnet tools/Sim/bin/Release/net8.0/IronFront.Sim.dll armytest`.

`planui.mjs` plays a battle plan end to end at 1280×720 on the "planwar" fixture (draw the front, the objective, a
neutral refused, assign, prepare, execute, stop one division, save, reload, continue, return, pause/resume, objective
taken); its engine-level twin is `IronFront.Sim.dll plantest`.

`plans2.mjs` covers battle plans' milestone 2: a front along the whole border, a chain of objectives, a fallback line
(fall back, dig in, back to the front), the panel's dangers, odds, supply forecast and battle reports, the odds tag on
the map, the supply map mode, a landing, and the plan panel in Chinese with no English left.

`stands.mjs` checks the 3D pilot (the Blender-made infantry stand): the viewer at each level of detail, the stands on
the map, and the frame-time benchmark with 0, 60 and 300 stands. It runs on the machine's GPU (`PW_SOFTWARE=1` for
SwiftShader) and prints which renderer it used.

**Run them against a dev server without hot reload.** With hot reload, Vite reloads the page whenever its socket is
slow to answer (as it is while software-rendered Chromium is busy for minutes), which destroys the test's page:

```sh
cd iron-front && NO_HMR=1 npx vite --port 5174 --strictPort &   # (the "iron-front-test" entry in .claude/launch.json)
cd tools/browser-tests && PW_BASE=http://localhost:5174 node plans2.mjs
```

`start.mjs` points at the Chromium build preinstalled in the cloud sessions; change `executablePath` (or drop it)
to run elsewhere.
