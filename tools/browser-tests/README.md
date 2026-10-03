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

`start.mjs` points at the Chromium build preinstalled in the cloud sessions; change `executablePath` (or drop it)
to run elsewhere.
