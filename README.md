# XRNewsGlobe

A VR globe for Meta Quest. Spin the Earth, pick a country, and hear its top story read out from where that country sits on the globe.

Built in Unity 6 as a team project for the KU Leuven XR course, spring 2026.

## What it does

- Grab and rotate a 3D globe with the Quest controllers, with haptic feedback.
- Select a country to open a news panel linked to it, showing its current top headline in the local language.
- Open the headline to read the full article, pulled from the source page.
- The story is read aloud from the country's position on the globe through Meta XR Audio's HRTF spatializer, so the voice moves as you turn the globe.
- A short sound before each story tells you whether it is positive, neutral or negative, over an ambient soundscape that ducks under the voice.

## How it's built

**Unity app** (`Assets/Scripts/`): XR Interaction Toolkit on OpenXR, the globe from WPM Globe Edition Lite, and the news and audio scripts.

**Backend** (`xrnewsglobe-backend/`): a small Node and Express proxy, so no API keys live on the headset.

| Endpoint | Does |
|---|---|
| `/news` | Top headlines per country from GNews |
| `/article` | Full article text, extracted with Mozilla Readability |
| `/tts` | Speech from OpenAI TTS |
| `/sentiment` | Positive, neutral or negative, from an OpenAI model |

## Running it

Backend:

```bash
cd xrnewsglobe-backend
npm install
# .env needs GNEWS_API_KEY, OPENAI_API_KEY and PORT=3001
npm start
```

Unity: open the project in Unity 6000.4, set **Base Url** on the `NewsClient` component to your backend, and build for Android (Quest).

GNews covers about 30 countries. Picking any other country shows a message instead of headlines.

## Who built what

- **Hugo Alonso**: backend, news flow from globe to panel, article extraction, spatial narration and the sound design.
- **[McCheadle](https://github.com/McCheadle)**: XR interaction, grabbing and rotation, haptics, wrist UI, country selection and the news panel.
