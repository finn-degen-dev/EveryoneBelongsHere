# That Same Classroom — Dialogue Editor

A zero-backend browser editor for `Assets/Resources/Story/*.json` so writers and artists can safely edit dialogue, portraits, choices, and exhibition board notes without touching Unity or game logic (`effects`, `flags`, `conditions`, coordinates).

## Hosting / Opening
Because the repo is currently **private**:
- **Local (zero setup):** Open `Docs/dialogue-editor/index.html` directly in any browser (works offline — all 6 portrait thumbnails are bundled inside `portraits.js`).
- **Online for your team (free):** Upload the `Docs/dialogue-editor/` folder to **Netlify Drop**, **Cloudflare Pages**, or **Vercel** (drag & drop `index.html` + `portraits.js`), **or** make the repo public / upgrade to GitHub Pro and enable **GitHub Pages** on `/Docs/dialogue-editor`.

## Collaborator Setup (5 minutes, one time)
1. Invite your writer/artist as a collaborator on `finn-degen-dev/EveryoneBelongsHere` (GitHub → **Settings → Collaborators**).
2. Each collaborator creates a fine-grained Personal Access Token:
   - GitHub → **Settings → Developer settings → Personal access tokens → Fine-grained tokens → Generate new token**
   - **Repository access:** Only select repositories → `EveryoneBelongsHere`
   - **Repository permissions:**
     - **Contents:** Read and write
     - **Pull requests:** Read and write
3. Open the Dialogue Editor, click **GitHub Settings**, paste the token, and click **Connect & Load Files**.
   - The token is stored **only in their browser** (`localStorage`).

## Editing Workflow
- **Main Story Flow / Free Roam:** Edit `speaker`, `portrait`, `text` (supports `<b>bold</b>`), `subtitle`/`chapter` (title cards), and choice labels. You can insert safe dialogue lines (`+ Line`) or delete simple lines without logic attached.
- **Exhibition Boards (`board_week*`):** Edit board headers, card labels, card inspect lines, bilingual Kanji/Hanzi tabs, and red-thread bridge captions. All desk coordinates stay locked.
- **Saving:** Click **Save Changes to GitHub** → keep **Open a Pull Request** selected. Every PR automatically runs `.github/workflows/validate-story-json.yml` to verify valid JSON and balanced `<b>` tags before merging.
- **Offline fallback:** Click **Open Local JSON…**, edit, then **Download File** and send it over.
