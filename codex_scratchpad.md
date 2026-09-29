## Session Log

- 2026-09-29 16:19 EDT — Supplied game folder check: compared every file in `/Users/jason/Downloads/ironfront-gameplay-iron-front-web/` with the tracked project; contents matched exactly with no added or missing files. Confirmed GitHub default branch and the live Netlify HTML, JS, WASM engine, and map match this version. No game changes, mistakes, or user corrections. Next time, compare a supplied archive before copying or redeploying it.
- 2026-09-29 14:57 EDT — Claude branch GitHub + Netlify sync: fast-forwarded two game commits from `origin/iron-front-web-as8ypx` onto private default branch `iron-front-web`, rebuilt the WASM engine and Vite site, passed `webtest`, and published Netlify deploy `6abc095c4476213380e87e01`. No user corrections. A macOS folder-picker click did not select `dist`; Go to Folder resolved it, and live engine/assets matched the build byte-for-byte. Next time, check remote feature branches when local status is clean and verify live WASM after upload.
- 2026-09-29 13:14 EDT — GitHub sync for Claude Cloud: committed 70 current game source/data files and pushed `iron-front-web` (GitHub default branch) to private `nctkorii/ironfront-gameplay`; engine build, web build, and `webtest` passed. No mistakes or user corrections. Root-repo staging kept Unity and web sources together while generated outputs stayed ignored. Next time, fetch and verify the private default branch before pushing new game work.
- 2026-09-29 — Netlify web republish: verified the 10:51 AM Netlify Drop deploy matched the current `iron-front/dist/index.html`, confirmed it became the published production deploy, and checked the public HTML, JS, CSS, engine loader, and map against local files (all HTTP 200 and byte-identical). No mistakes or user corrections. The already uploaded deploy worked; no second upload was needed. Next time, check recent deploys before uploading and verify the published files against `dist`.
- 2026-09-29 — Web republish preparation: rebuilt the current C# WebAssembly engine and Vite site, passed the gameplay API smoke test, and verified the production preview and key assets return HTTP 200. No mistakes or user corrections. The previous public site is not linked in this workspace, so identifying the live deployment remains necessary. Next time, record the site ID or URL after publishing to make updates direct.
- 2026-09-29 — GitHub folder upload: pushed the top-level repo, including `IronFront/`, `iron-front/`, and `tools/`, to private `nctkorii/ironfront-gameplay`; backed up the nested web `.git` under the root `.git/backups/` so future commands use one repo. A new C# source appeared during the push and compiled successfully. Small mistake: left a `?` unquoted in a `gh api` path under zsh; corrected by quoting the path. No user corrections. Next time, quote shell arguments containing glob characters and push from the top level.
- 2026-09-29 — Unity folder dependency question: traced the web WebAssembly build to C# under `IronFront/Assets/IronFront/Core/` and map generation to `IronFront/Assets/IronFront/Resources/`. No mistakes or user corrections. Project references showed why web development edits Unity-folder files. Next time, warn that deleting the whole Unity folder breaks engine and map rebuilds; only separate it after relocating shared sources and updating paths.
- 2026-09-28 16:55 EDT — Folder roles: confirmed `iron-front/` is the playable Vite/Preact web and Electron app, while `IronFront/` is the Unity project and source of the shared C# rules compiled into browser WebAssembly. No mistakes or user corrections. Project references made the dependency clear. Next time, describe both as parts of the game and specify which folder to edit for UI versus rules.
- 2026-09-28 16:05 EDT — Feature inventory: reviewed the edited Vite UI and shared C# simulation, grouped implemented systems by sector, and ran the `webtest` smoke test through 12 turns with save/load. No mistakes or user corrections. Source review and the API test worked; a full browser playthrough was not performed. Next time, distinguish code-backed features from depth limits and verify marketing copy against simulation rules.
- 2026-09-28 15:58 EDT — Public hosting guidance: confirmed `iron-front/dist/` is a 25 MB self-contained static build with the browser engine; no deployment target or Git remote is configured. No mistakes or user corrections. Netlify Drop documentation supports deploying this prebuilt folder directly. Next time, distinguish a local preview from a public live URL before describing hosting.
- 2026-09-28 15:54 EDT — Iron Front browser preview: identified `iron-front/` as the editable web app, rebuilt its .NET browser engine and Vite app, and started a local preview at http://127.0.0.1:5173/. Mistake: initially looked for this scratchpad at the repo root before finding the older copy inside `iron-front/`; created the required root file. No user corrections. Builds and HTTP checks passed; full gameplay remains for the user to inspect. Next time, read this root scratchpad first and check for nested history.

## Mistakes & Corrections

- [tooling] If a macOS upload picker ignores a folder row click, use Go to Folder (`Cmd+Shift+G`) with the exact `dist` path, then verify the published deploy.
- [tooling] Quote `gh api` paths containing `?` in zsh to prevent glob expansion.
- [communication] A user asking to “host” a site may mean a public URL; state clearly when a preview is local only and give the live publishing path.
- [tooling] When a root scratchpad is missing, check for nested history before creating the required root file.

## What Worked / What Didn’t

- Netlify project `lustrous-buttercream-a9f5df` hosts the public web game at https://lustrous-buttercream-a9f5df.netlify.app/; deploy `6abc095c4476213380e87e01` is published and its game engine matches the 2026-09-29 build.
- The `tools/Sim` `webtest` command exercises the web API through 12 turns and save/load; it passed on 2026-09-28.
- Menu copy says play continues beyond 1945, but `Turns.EndYear` is 1946.
- `iron-front/` contains the Vite/Preact web source; `IronFront/` is the Unity project, and `web/` contains generated assets.
- `PATH=/Users/jason/.dotnet:$PATH npm run engine` refreshed the browser WASM build; `npm run build` passed.

## User Preferences

- Keep the latest game code on the private GitHub default branch so Claude Cloud can access it.
- For the whole `Mandate of Heaven` project, preserve the directory structure in a private GitHub repository named `ironfront-gameplay`.
- The user wants Iron Front available at a public live URL for progress checks.
- For progress checks, run the latest edited web game locally and provide a direct browser link.
- Preserve existing game features while preparing previews.

## Repo-Specific Conventions

- Claude Cloud may push game changes to a new remote branch; fetch and inspect descendants of `iron-front-web` before updating the default branch and Netlify.
- Do not remove `IronFront/` wholesale while `tools/Core/IronFront.Core.csproj` and `tools/Sim/Program.cs` reference its Core and Resources files.
- `iron-front/` is the web/Electron app; `IronFront/Assets/IronFront/Core/` holds shared C# game rules used by both Unity and the browser WebAssembly engine.
- Run web commands from `iron-front/`; the browser engine comes from `tools/Web/` via `npm run engine`.
- An older scratchpad with desktop packaging history lives at `iron-front/codex_scratchpad.md`.

## Open Questions / Next Time

- Future web updates: build from `iron-front/`, publish to the existing Netlify project `lustrous-buttercream-a9f5df`, then compare representative live files with `dist`.
