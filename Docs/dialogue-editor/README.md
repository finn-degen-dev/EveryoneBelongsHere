# That Same Classroom — Dialogue Editor

A zero-backend browser editor for `Assets/Resources/Story/*.json` so writers and artists can safely edit dialogue, portraits, choices, and exhibition board notes without touching Unity or game logic (`effects`, `flags`, `conditions`, coordinates).

## Live URL (GitHub Pages)
- **Editor:** `https://finn-degen-dev.github.io/EveryoneBelongsHere/`
- Deployed automatically from `Docs/dialogue-editor/` via `.github/workflows/deploy-dialogue-editor.yml`.
- Also works offline by opening `Docs/dialogue-editor/index.html` directly in any browser (all 6 portrait thumbnails are bundled inside `portraits.js`).

## Collaborator Setup (2 minutes, one time)
1. Invite your writer/artist as a collaborator on `finn-degen-dev/EveryoneBelongsHere` (GitHub → **Settings → Collaborators**).
2. Each collaborator creates a **Classic** Personal Access Token *(GitHub's fine-grained tokens only list repos you personally own, not another user's repo)*:
   - GitHub → **Settings → Developer settings → Personal access tokens → Tokens (classic) → Generate new token (classic)**
   - Give it a name (e.g., `Dialogue Editor`) and an expiration date.
   - Under **Scopes**, check **only `public_repo`** (gives read/write access to public repos where they're a collaborator, without touching private repos).
3. Open `https://finn-degen-dev.github.io/EveryoneBelongsHere/`, click **GitHub Settings**, paste the `ghp_...` token, and click **Connect & Load Files**.
   - The token is stored **only in their browser** (`localStorage`).

## Editing Workflow
- **Main Story Flow / Free Roam:** Edit `speaker`, `portrait`, `text` (supports `<b>bold</b>`), `subtitle`/`chapter` (title cards), and choice labels. You can insert safe dialogue lines (`+ Line`) or delete simple lines without logic attached.
- **Exhibition Boards (`board_week*`):** Edit board headers, card labels, card inspect lines, bilingual Kanji/Hanzi tabs, and red-thread bridge captions. All desk coordinates stay locked.
- **Saving:** Click **Save Changes to GitHub** → keep **Open a Pull Request** selected. Every PR automatically runs `.github/workflows/validate-story-json.yml` to verify valid JSON and balanced `<b>` tags before merging.
- **Offline fallback:** Click **Open Local JSON…**, edit, then **Download File** and send it over.
