# XRNewsGlobe — Remaining Tasks

A running checklist of what's left to build. Tick items off as we finish them.

Legend: `[ ]` = to do, `[x]` = done, `[~]` = in progress.

---

## Phase 1 — Verify the plumbing

- [x] Backend proxy reachable at `http://localhost:3001/news`
- [x] Unity C# scripts created under `Assets/Scripts/News/`
- [x] **Test `NewsDemo` in the Unity Editor** — confirmed `us` returns headlines, logs to Console
- [x] **Switched upstream from NewsAPI → GNews** (NewsAPI free tier only supported `us`)
- [x] Verified multiple countries via GNews: `us`, `gb`, `de` work; `jp` needs `lang=ja`
- [x] Update `NewsClient.cs` to accept a `lang` parameter and pass it through
- [x] Confirm the Console shows a clear error (not a crash) when you pass a bogus code — backend now rejects unsupported codes with HTTP 400
- [x] Discovered: UK's ISO code is `gb`, not `uk`. GNews silently falls back to a global English feed on unknown codes, so we added a whitelist.

---

## Phase 2 — Connect the globe to the news

The globe asset (WPMapGlobeEditionLite) knows about countries, but it uses its own country names/IDs. NewsAPI uses 2-letter ISO codes (`us`, `gb`, …). We need a bridge.

- [x] Find out how WPMapGlobeEditionLite reports the clicked country — polling `countryLastClicked` (int index into `countries[]`); no events. Country class exposes `name` (English) but **no ISO code**.
- [x] Build a mapping table: globe's country name → ISO 2-letter code + preferred language (`CountryCodeMap.cs`, 27 entries)
- [x] Write a `GlobeNewsBridge` script that listens for country clicks and calls `NewsClient.FetchHeadlines(...)`
- [ ] **Test: click a country on the globe → headlines appear in Console**

---

## Phase 3 — Show the news in the scene

Right now headlines only go to the Console. Users need to actually see them.

- [ ] Design a simple UI panel (world-space Canvas) with: country name, article title, description, thumbnail image
- [ ] Download article images asynchronously (`UnityWebRequestTexture`)
- [ ] Add previous/next buttons to scroll through articles
- [ ] Show a loading spinner while fetching
- [ ] Show a friendly error message if the fetch fails or the country isn't supported

---

## Phase 4 — Handle the "country not supported" problem

NewsAPI's top-headlines only covers ~54 countries. Clicking on, say, Bolivia returns nothing.

- [ ] Decide the fallback strategy (options: search by country name via `/everything`, show "no news available", or use a different news source)
- [ ] If we go with `/everything`: add a second backend route `/news/search?q=<countryName>`
- [ ] Update `NewsClient` to automatically retry via the fallback when top-headlines is empty
- [ ] Build a lookup of country ISO code → human-readable name (for the `/everything` query)

---

## Phase 5 — XR integration

This is an XR project — the globe needs to work in a headset.

- [ ] Confirm the target platform (Meta Quest? Vision Pro? PC VR?)
- [ ] Import/configure the appropriate XR plugin (OpenXR, Meta XR SDK, etc.)
- [ ] Set up an XR rig in the scene (camera, controllers, hand tracking if needed)
- [ ] Convert globe clicks to XR ray/hand interactions
- [ ] Position the news UI panel so it's readable at XR scale
- [ ] Test on device, not just in the Editor

---

## Phase 6 — Backend outside localhost

Once the build runs on a headset, `localhost:3001` won't work — the headset can't reach your laptop.

- [ ] Pick a hosting option (Render, Railway, Fly.io, or tunnel via ngrok for demos)
- [ ] Deploy the Node backend
- [ ] Update `NewsClient.baseUrl` to the public URL
- [ ] Add CORS headers to the backend if needed
- [ ] Add basic rate limiting to the backend so we don't burn through the NewsAPI free tier

---

## Phase 7 — Nice-to-haves

- [ ] Cache responses on the backend (e.g. 10-minute TTL) to reduce NewsAPI calls
- [ ] Add a language filter (`?language=en`) to the backend route
- [ ] Add a category filter (business, tech, sports, etc.)
- [ ] Log clicks + countries viewed (for the report/demo)
- [ ] Polish: sound effects, smooth camera zoom when a country is selected
- [ ] Record a short demo video for the university submission

---

## Known issues / open questions

- [ ] **Port conflict:** another process is using port 3000 on this machine. We moved the backend to 3001 — if that also becomes a problem, switch again.
- [ ] **API key security:** the key is in `xrnewsglobe-backend/.env` (not committed). Anyone with repo access to the backend server will see it. Fine for uni project, not for production.
- [ ] **NewsAPI free tier:** 100 requests/day, dev use only, 24-hour delay on historical data. Confirm this is enough for demo + testing.
