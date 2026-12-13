# Roadmap & Future Ideas

## Spatial "Observation vs. Assumption" Micro-Simulation
- **Goal:** Make the classroom feel alive and readable spatially with minimal artist animation (1–2 static sprites per student + 3–4 tiny 1-frame doodle icons like `...`, `💬`, `〰️`, `?`).
- **Procedural motion in C#:**
  - Subtle breathing (`localScale.y` sine wave `1.00 -> 1.02`).
  - Snappy glance / turn-away (`SpriteRenderer.flipX` + `0.08s` squash-and-stretch pop).
  - Subtle lean/tilt (`±3°`) toward deskmates when whispering, or shifting slightly away when `classroomSafety` drops.
- **Spatial storytelling:** Adjust student seating/clustering and pop doodle icons above heads driven by `StoryState` (`yumaTrust`, `classroomSafety`, `peerUnderstanding`) so players must observe before assuming.
