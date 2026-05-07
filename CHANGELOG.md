# XRNewsGlobe — Changelog

A plain-English log of what we've built and why. Newest entries at the top.

---

## 2026-04-23 — Globe clicks now fetch news

**What changed**

Two new scripts under `Assets/Scripts/News/`:

- `CountryCodeMap.cs` — a lookup table: globe country name → (ISO code, preferred language). Contains the 27 countries that are both in the globe asset AND supported by GNews. Examples: `"United Kingdom" → gb/en`, `"Japan" → jp/ja`, `"Germany" → de/de`.
- `GlobeNewsBridge.cs` — a MonoBehaviour that listens for globe clicks, looks up the ISO/lang pair, and calls `NewsClient.FetchHeadlines`. Prints results to the Console for now.

**Why**

The globe asset (WPMapGlobeEditionLite) reports clicks as an English country name like `"United States of America"`, but GNews needs an ISO 2-letter code like `us`. The bridge script handles that translation. It also picks a sensible language per country (Japan gets Japanese, Brazil gets Portuguese, etc.) because GNews filters by country AND language.

**How to test**

1. In the Hierarchy, create an empty GameObject called `NewsBridge` (or reuse `NewsTester` — just remove `NewsDemo` first).
2. Add components: `News Client` + `Globe News Bridge`.
3. The `Globe` field in the bridge will auto-find `WorldMapGlobe`, but you can drag it in manually too.
4. Press Play. Click on countries in the globe → headlines should print in the Console.
5. Click on a country not in the 27 supported (e.g. Mexico, Argentina) → you'll get a "not supported by GNews" log, no crash.

**Gotchas**

- The globe dataset doesn't include Taiwan, Hong Kong, or Singapore (so those 3 GNews-supported countries are unreachable via clicks).
- Each click uses one of your 100 daily GNews requests. Be mindful when demoing.
- The double-click protection (`lastHandledCountry`) means clicking the same country twice in a row does nothing — click elsewhere first to re-fetch.

---

## 2026-04-23 — Country whitelist + language parameter

**What changed**

- Backend now rejects unsupported country codes with HTTP 400 instead of silently falling back to GNews's global feed.
- Unity `NewsClient` / `NewsDemo` gained a `Language Code` field (default `en`).

**Why**

Testing `uk` and `zz` both returned ~2.4 million "global English" results because GNews treats unknown country codes as "no filter". That made the whole app feel broken in a confusing way. Now the failure mode is explicit — the Unity Console shows `Request failed (400)` and we know exactly why.

**Supported country codes** (30 total): au, br, ca, cn, eg, fr, de, gr, hk, in, ie, il, it, jp, nl, no, pk, pe, ph, pt, ro, ru, sg, es, se, ch, tw, ua, **gb** (UK), us.

**Important:** UK = `gb`, not `uk`. That one tripped us up.

---

## 2026-04-23 — Switched from NewsAPI to GNews

**What changed**

The backend now calls **GNews** (gnews.io) instead of NewsAPI. We kept NewsAPI's response shape on our side, so the Unity client didn't need any changes — the proxy translates GNews → NewsAPI format before sending it back.

New things in `xrnewsglobe-backend/.env`:
- `GNEWS_API_KEY` — your GNews key
- (We kept `NEWS_API_KEY` too, just in case we want to use both later.)

**Why**

NewsAPI's free tier turned out to only support `us` for country filtering — every other country returned zero results. Their paid tiers start at $449/month, which is absurd for a uni project. GNews's free tier (100 requests/day) actually filters by ~30 countries.

**New capability**

The `/news` route now accepts two query params:
- `country` — ISO 2-letter code (e.g. `us`, `gb`, `de`, `jp`)
- `lang` — ISO 2-letter language code (e.g. `en`, `de`, `ja`, `fr`). Default is `en`.

GNews filters by **both** country and language together. That means Japan with `lang=en` returns nothing (Japanese sites publish in Japanese) — you need `country=jp&lang=ja` to get real results.

**Gotchas**

- **Rate limit:** GNews blocks bursts hard. Wait ~4 seconds between requests during testing.
- **Daily limit:** 100 requests/day on the free plan. Burn through those during debugging and you're done until UTC midnight.
- **Supported countries (~30):** au, br, ca, cn, eg, fr, de, gr, hk, in, ie, il, it, jp, nl, no, pk, pe, ph, pt, ro, ru, sg, es, se, ch, tw, ua, gb, us. Anything else returns empty.

---

## 2026-04-23 — Unity news client added

**What changed**

Added three C# scripts under `Assets/Scripts/News/`:

- `NewsModels.cs` — shapes the JSON we get back from our backend into C# objects (one article has a title, description, url, image, etc.).
- `NewsClient.cs` — the piece that actually calls our backend. You give it a country code ("us", "gb", "jp") and it asks `http://localhost:3001/news?country=xx`, then hands the results back to you.
- `NewsDemo.cs` — a tiny test component. Drop it on any GameObject along with `NewsClient`, press Play, and it prints the top 5 headlines to the Unity Console.

**Why**

The Unity scene needs a way to talk to the backend. Without this, the globe is just geometry — no data flows in. These scripts are the bridge.

**How to test it in Unity**

1. In the Hierarchy, create an empty GameObject (name it `NewsTester`).
2. Add the `NewsClient` component and the `NewsDemo` component to it.
3. Make sure the backend is running (`npm start` in `xrnewsglobe-backend/`).
4. Press Play → check the Console. You should see 5 article titles.
5. Change `countryCode` in the Inspector ("gb", "de", "jp", etc.) to try other countries.

**Gotcha — country filtering**

NewsAPI only supports about 54 countries for top headlines (the common ones: US, UK, DE, FR, IT, ES, JP, CN, IN, BR, MX, RU, CA, AU, etc.). If you pass a country code it doesn't support, you'll get an empty list. For a globe where users can click *any* country, we'll later add a fallback using NewsAPI's `/everything` search endpoint.

---

## 2026-04-23 — Node.js backend (proxy) created

**What changed**

Created a new folder next to the Unity project:

```
XR PROJECT/
├── XRNewsGlobe/          ← Unity project
└── xrnewsglobe-backend/  ← Node.js proxy (new)
```

Inside `xrnewsglobe-backend/`:

- `server.js` — a tiny Express web server with two endpoints:
  - `GET /health` → returns `{"ok":true}` (just to confirm it's alive).
  - `GET /news?country=us` → calls NewsAPI with our secret key and returns the articles.
- `package.json` — lists the libraries we need (`express`, `dotenv`).
- `.env` — stores the NewsAPI key and the port number. **This file is secret and not committed to git.**
- `.env.example` — a template so teammates know which variables to fill in.
- `.gitignore` — tells git to ignore `node_modules/` and `.env`.

**Why**

Unity shouldn't call NewsAPI directly because:
1. The API key would be baked into the built game and anyone could steal it.
2. NewsAPI's free tier blocks browser/client requests.

A small server sitting in the middle fixes both problems. Unity asks *our* server, *our* server asks NewsAPI with the secret key, and passes the articles back.

**Port note**

Port 3000 was already used by another process on this machine, so the backend listens on **3001** instead. The `.env` file has `PORT=3001`.

**How to run it**

```bash
cd "/Users/throxy/THROXY PROJECTS/UNIVERSITY/XR PROJECT/xrnewsglobe-backend"
npm install      # only needed the first time
npm start
```

Then open `http://localhost:3001/health` in a browser. You should see `{"ok":true}`.

---

## 2026-04-23 — Initial Unity project + globe asset

**What changed**

Imported the WPMapGlobeEditionLite asset into Unity. Committed base Unity project files.

**Why**

This gives us the 3D globe geometry + country data we'll visualize news on top of.
