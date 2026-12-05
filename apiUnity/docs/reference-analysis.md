# Reference analysis — Human Anatomy VR → Anatomia AR

## 1. Scope and method

| Source | Access | Used for |
|---|---|---|
| PlayStation Store page `store.playstation.com/fr-fr/concept/233596/` | ✅ read on 2026‑11‑14 | **Verified** product facts (§2) |
| Game binaries / Unity project of Human Anatomy VR | ❌ not accessible (PS5 title, DRM-protected) | — |
| REA (`github.com/morluto/rea`) | ❌ not configured in this workspace; no authorized local target exists | — |

**REA was not used.** REA is an MCP server that analyses binaries, apps and runtime behaviour you have locally. The only reference artifact here is a store page for a console game. No accessible, authorized binary exists, and we did not try to get, extract or bypass protections on one. No REA results appear in this document.

Labels used below:
- **VERIFIED**: stated on the public store page.
- **ASSUMED**: typical behaviour of VR anatomy atlases in this genre. Not observed in Human Anatomy VR itself, and used only as design inspiration.

## 2. Verified facts (store page)

- Title "Human Anatomy VR", publisher Virtual Medicine s. r. o., PS5 + **PlayStation VR2 required**, PS VR2 Sense controllers, released 23/07/2023, PEGI 3, 1 player, offline. **VERIFIED**
- Audience: sports/fitness enthusiasts, high-school, medical and nursing students, universities, health professionals. **VERIFIED**
- **Two study levels**, chosen at start and changeable at any time: Level 1 high school (simplified), Level 2 university (detailed). **VERIFIED**
- **15 body systems, 13,000+ anatomical structures**, bone mapping with 5,000 bone features (parts, surfaces, borders, landmarks), 21 microanatomy models, **500+ movement animations**. **VERIFIED**
- 16 on-screen languages including French; English voice. **VERIFIED**
- Play styles: seated, standing, room-scale (2 × 2 m minimum). **VERIFIED**
- The page does **not** mention quizzes or dissection.

## 3. Feature inventory and how Anatomia AR maps it

| Reference capability | Status | Anatomia AR implementation (original) |
|---|---|---|
| Multiple body systems | VERIFIED (15) | Architecture for 6 systems (`AnatomySystemData`). Respiratory complete; 5 shown as "coming soon" |
| Many selectable structures | VERIFIED | 54 selectable meshes grouped into 9 organs (`OrganView` → `OrganData`) |
| Study levels | VERIFIED | Not yet (single level for 10–15 year olds). Extension point: per-level texts on `OrganData` |
| Movement animations | VERIFIED | Procedural breathing simulation (diaphragm, lungs, ribs, sternum) |
| Multilingual UI | VERIFIED | French first, English complete (`ui_strings.txt` + `LocalizedText`) |
| Seated / standing / room-scale | VERIFIED | AR placement on a table or the floor at life size; 3D orbit mode as a fallback |
| Point-and-select organs, highlight, info panel | ASSUMED | Tap selection, pulsing rim highlight, bottom sheet / side panel |
| Hide / isolate / transparency, layers | ASSUMED | Per-organ hide, isolate, see-through; per-layer visibility and opacity |
| Labels | ASSUMED | Screen-space labels with leader lines |
| Quizzes | **not on page** | Our own design: MCQ + "tap the structure" challenges, scoring, stars, progress |
| Guided learning | ASSUMED | 8-step guided tour that focuses each organ |

## 4. Interaction specification (Anatomia AR)

| Context | Gesture | Result |
|---|---|---|
| AR scanning | move device | horizontal planes detected, reticle appears |
| AR scanning | tap / "Placer ici" | model placed at life size, facing the user, anchored |
| AR placed | 1-finger drag | move on the surface |
| AR placed | 2-finger twist | rotate about the vertical axis |
| AR placed | pinch | scale ×0.25 – ×3 |
| 3D mode | drag / pinch / twist / 2-finger pan | orbit / zoom / yaw / pan (mouse: left, wheel, right, middle) |
| Both | tap organ | select + info panel; first view counted as a "discovery" |
| Both | tap empty space | deselect |
| Quiz identify | tap organ | answer; on a wrong answer the correct organ blinks |
| Any | Android back / Esc | closes the top panel, then navigates back |

Picking ignores hidden parts and parts below 35 % opacity, so users can tap through a see-through rib cage.

## 5. Reusable architectural patterns adopted

1. **Data-driven content**: organ, system, quiz and tour content lives in ScriptableObjects, separate from meshes.
2. **One visual-state function**: hidden, ghosted, isolated, layer and highlight states all go through `AnatomyModel.ApplyAll`, so they can never conflict.
3. **Mode-agnostic model**: the same prefab runs in AR and 3D; only the camera rig and gesture routing change.
4. **Event bus** between AR, anatomy, simulation, education and UI.
5. **Editor automation**: scenes and prefabs are generated and validated by code, not hand-wired.

## 6. Originality

No code, model, texture, text, branding or UI asset from Human Anatomy VR was used or viewed. Models come from Z-Anatomy and BodyParts3D (CC BY-SA, see `asset-manifest.md`). The UI, icons (vector, drawn in code), texts and quiz content were written for this project.
