require('dotenv').config();
const express = require('express');
const { JSDOM } = require('jsdom');
const { Readability } = require('@mozilla/readability');

const app = express();
const PORT = process.env.PORT || 3000;
const GNEWS_API_KEY = process.env.GNEWS_API_KEY;
const OPENAI_API_KEY = process.env.OPENAI_API_KEY;
const OPENAI_TTS_MODEL = process.env.OPENAI_TTS_MODEL || 'tts-1';
const OPENAI_TTS_VOICE = process.env.OPENAI_TTS_VOICE || 'alloy';
const OPENAI_SENTIMENT_MODEL = process.env.OPENAI_SENTIMENT_MODEL || 'gpt-4o-mini';
const SENTIMENT_TIMEOUT_MS = 6000;
const SENTIMENT_MAX_CHARS = 600;

// Article bodies are too long for query-string GETs (URL-too-long on proxies),
// so /tts also accepts POST with a JSON body. 20KB cap is generous for the 4k
// char OpenAI input ceiling.
app.use(express.json({ limit: '20kb' }));

// GNews top-headlines supported countries. Codes outside this list silently
// fall back to a global English feed, which is misleading — we reject them.
const SUPPORTED_COUNTRIES = new Set([
  'au', 'br', 'ca', 'cn', 'eg', 'fr', 'de', 'gr', 'hk', 'in', 'ie', 'il',
  'it', 'jp', 'nl', 'no', 'pk', 'pe', 'ph', 'pt', 'ro', 'ru', 'sg', 'es',
  'se', 'ch', 'tw', 'ua', 'gb', 'us',
]);

// Maximum length of text accepted by /tts. OpenAI's TTS API caps input at
// 4096 characters per request, but Render's free tier kills any HTTP
// connection that takes longer than ~30s — and OpenAI needs ~30s+ to
// synthesise 4k chars. 2000 chars keeps us comfortably inside that budget
// (~22s end-to-end at typical OpenAI latencies) while still reading the
// lede + a couple of paragraphs of an article.
const TTS_MAX_CHARS = 2000;
const TTS_TIMEOUT_MS = 28000;

app.get('/health', (req, res) => {
  res.json({ ok: true });
});

app.get('/news', async (req, res) => {
  if (!GNEWS_API_KEY) {
    return res.status(500).json({ status: 'error', message: 'GNEWS_API_KEY not set' });
  }

  const country = (req.query.country || 'us').toLowerCase();
  const lang = req.query.lang || 'en';
  const max = req.query.max || 10;

  if (!SUPPORTED_COUNTRIES.has(country)) {
    return res.status(400).json({
      status: 'error',
      message: `Country '${country}' is not supported. Supported codes: ${[...SUPPORTED_COUNTRIES].join(', ')}`,
    });
  }

  const url = `https://gnews.io/api/v4/top-headlines?country=${encodeURIComponent(country)}&lang=${encodeURIComponent(lang)}&max=${encodeURIComponent(max)}&apikey=${GNEWS_API_KEY}`;

  try {
    const response = await fetch(url);
    const data = await response.json();

    if (!response.ok) {
      return res.status(response.status).json({
        status: 'error',
        message: data.errors ? JSON.stringify(data.errors) : `Upstream returned ${response.status}`,
      });
    }

    // Map GNews shape → NewsAPI shape so the Unity client stays unchanged.
    const articles = (data.articles || []).map((a) => ({
      source: { id: null, name: a.source && a.source.name ? a.source.name : null },
      author: null,
      title: a.title,
      description: a.description,
      url: a.url,
      urlToImage: a.image,
      publishedAt: a.publishedAt,
      content: a.content,
    }));

    res.json({
      status: 'ok',
      totalResults: data.totalArticles || articles.length,
      articles,
    });
  } catch (err) {
    res.status(502).json({ status: 'error', message: `Upstream request failed: ${String(err)}` });
  }
});

const ARTICLE_FETCH_TIMEOUT_MS = 5000;

app.get('/article', async (req, res) => {
  const url = req.query.url;
  if (typeof url !== 'string' || !/^https?:\/\//i.test(url)) {
    return res.status(400).json({ error: 'url query param required' });
  }

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), ARTICLE_FETCH_TIMEOUT_MS);

  try {
    const response = await fetch(url, {
      signal: controller.signal,
      headers: { 'User-Agent': 'Mozilla/5.0 XRNewsGlobeBot/1.0' },
      redirect: 'follow',
    });
    if (!response.ok) {
      return res.status(422).json({ error: 'Could not extract article' });
    }
    const html = await response.text();
    const dom = new JSDOM(html, { url });
    const parsed = new Readability(dom.window.document).parse();
    if (!parsed || !parsed.textContent || !parsed.textContent.trim()) {
      return res.status(422).json({ error: 'Could not extract article' });
    }
    res.json({
      title: parsed.title || '',
      textContent: parsed.textContent.trim(),
      excerpt: parsed.excerpt || '',
    });
  } catch (err) {
    res.status(422).json({ error: 'Could not extract article' });
  } finally {
    clearTimeout(timer);
  }
});

// Strip control characters and clamp length. Keeps spoken text safe and bounded.
function sanitizeTtsText(raw) {
  if (typeof raw !== 'string') return '';
  // eslint-disable-next-line no-control-regex
  const cleaned = raw.replace(/[\x00-\x1F\x7F]/g, ' ').trim();
  return cleaned.length > TTS_MAX_CHARS ? cleaned.slice(0, TTS_MAX_CHARS) : cleaned;
}

// /tts — synthesises speech via OpenAI's TTS API and streams the MP3 back
// to the client. Unity decodes the response with AudioType.MPEG and plays
// it on a 3D AudioSource. Voice + model overridable via OPENAI_TTS_VOICE /
// OPENAI_TTS_MODEL env vars. Accepts either GET ?text=... (short input) or
// POST { text } (preferred for article bodies — query strings cap out on
// proxies around ~8KB).
async function handleTtsRequest(req, res) {
  if (!OPENAI_API_KEY) {
    return res.status(500).json({ status: 'error', message: 'OPENAI_API_KEY not set' });
  }

  const raw = req.method === 'POST' ? (req.body && req.body.text) : req.query.text;
  const text = sanitizeTtsText(raw);
  if (!text) {
    return res.status(400).json({ status: 'error', message: 'text param required' });
  }

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), TTS_TIMEOUT_MS);

  try {
    const upstream = await fetch('https://api.openai.com/v1/audio/speech', {
      method: 'POST',
      signal: controller.signal,
      headers: {
        'Authorization': `Bearer ${OPENAI_API_KEY}`,
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        model: OPENAI_TTS_MODEL,
        voice: OPENAI_TTS_VOICE,
        input: text,
        response_format: 'mp3',
      }),
    });

    if (!upstream.ok) {
      const errBody = await upstream.text().catch(() => '');
      console.error('[tts] OpenAI error', upstream.status, errBody);
      return res.status(502).json({
        status: 'error',
        message: `OpenAI TTS returned ${upstream.status}`,
      });
    }

    res.setHeader('Content-Type', 'audio/mpeg');
    res.setHeader('Cache-Control', 'no-store');

    const buf = Buffer.from(await upstream.arrayBuffer());
    res.send(buf);
  } catch (err) {
    console.error('[tts] request failed:', err.message || err);
    if (!res.headersSent) {
      res.status(502).json({ status: 'error', message: 'TTS request failed' });
    }
  } finally {
    clearTimeout(timer);
  }
}

app.get('/tts', handleTtsRequest);
app.post('/tts', handleTtsRequest);

// /sentiment — classifies a headline as positive / neutral / negative via
// gpt-4o-mini. Unity uses the result to pick a ping pitch played just before
// the TTS narration. Single-word completion keeps tokens (and latency) minimal.
app.post('/sentiment', async (req, res) => {
  if (!OPENAI_API_KEY) {
    return res.status(500).json({ status: 'error', message: 'OPENAI_API_KEY not set' });
  }

  const raw = req.body && req.body.text;
  const text = typeof raw === 'string' ? raw.trim().slice(0, SENTIMENT_MAX_CHARS) : '';
  if (!text) {
    return res.status(400).json({ status: 'error', message: 'text param required' });
  }

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), SENTIMENT_TIMEOUT_MS);

  try {
    const upstream = await fetch('https://api.openai.com/v1/chat/completions', {
      method: 'POST',
      signal: controller.signal,
      headers: {
        'Authorization': `Bearer ${OPENAI_API_KEY}`,
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({
        model: OPENAI_SENTIMENT_MODEL,
        temperature: 0,
        max_tokens: 4,
        messages: [
          {
            role: 'user',
            content: `Classify the sentiment of this headline as positive, neutral, or negative. Reply with only one word.\n\nHeadline: ${text}`,
          },
        ],
      }),
    });

    if (!upstream.ok) {
      const errBody = await upstream.text().catch(() => '');
      console.error('[sentiment] OpenAI error', upstream.status, errBody);
      return res.status(502).json({ status: 'error', message: `OpenAI returned ${upstream.status}` });
    }

    const data = await upstream.json();
    const word = (data.choices && data.choices[0] && data.choices[0].message && data.choices[0].message.content || '')
      .toLowerCase()
      .replace(/[^a-z]/g, '');
    const sentiment = (word === 'positive' || word === 'negative') ? word : 'neutral';
    res.json({ status: 'ok', sentiment });
  } catch (err) {
    console.error('[sentiment] request failed:', err.message || err);
    if (!res.headersSent) {
      res.status(502).json({ status: 'error', message: 'sentiment request failed' });
    }
  } finally {
    clearTimeout(timer);
  }
});

app.listen(PORT, () => {
  console.log(`xrnewsglobe-backend listening on http://localhost:${PORT}`);
});
