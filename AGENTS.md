# That Same Classroom — Agent Rules (Unity 6 2D URP + Unity CLI)

## Token & Scope Discipline
- Keep architecture simple, modular, and data-driven (JSON sequences in `Assets/Resources/Story/`).
- Do NOT write bloated boilerplate or over-engineer systems.
- Never hand-edit `.unity`, `.prefab`, or `.meta` YAML files—wire scenes via C# bootstrap or `unity` CLI.
- Use direct `unity` CLI commands (`unity status`, `unity command script eval`, `unity command editor.playmode start/stop`, `unity logs`).
- Verify every milestone in Play Mode via a `[CliCommand]` smoke test + offscreen `RenderTexture` screenshot to `Docs/_captures/latest.png` with zero console errors.
- For story/dialogue PRs: do **not** rewrite or polish phrasing/tone — only fix spelling errors, logical/branching bugs (e.g. missing `condition`s, unreachable steps, wrong old names), and clear speaker/`portraitId`/`type` mistakes.

## Art & Rendering Target (2D Isometric Classroom)
- 2D Orthographic camera with Y-axis Transparency Sort (`(0, 1, 0)`).
- Placeholder greybox sprites for now (clean geometric isometric floor, walls, desks, character standees) ready to swap with hand-drawn 2D PNGs later.
