require('dotenv').config();
const express = require('express');
const { execFile } = require('child_process');
const fs = require('fs');
const path = require('path');
const os = require('os');
const crypto = require('crypto');
const { JSDOM } = require('jsdom');
const { Readability } = require('@mozilla/readability');

const app = express();
const PORT = process.env.PORT || 3000;
const GNEWS_API_KEY = process.env.GNEWS_API_KEY;

// GNews top-headlines supported countries. Codes outside this list silently
// fall back to a global English feed, which is misleading — we reject them.
const SUPPORTED_COUNTRIES = new Set([
  'au', 'br', 'ca', 'cn', 'eg', 'fr', 'de', 'gr', 'hk', 'in', 'ie', 'il',
  'it', 'jp', 'nl', 'no', 'pk', 'pe', 'ph', 'pt', 'ro', 'ru', 'sg', 'es',
  'se', 'ch', 'tw', 'ua', 'gb', 'us',
]);

// Maximum length of text accepted by /tts. Prevents runaway synthesis jobs
// and keeps clip sizes reasonable for streaming to the Unity client.
const TTS_MAX_CHARS = 800;
const TTS_TIMEOUT_MS = 20000;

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

function unlinkQuiet(p) {
  fs.unlink(p, () => {});
}

// GET /tts?text=...
// Returns audio/wav binary synthesised from the OS's native TTS:
//   macOS  -> `say`
//   Linux  -> `espeak`
//   win32  -> PowerShell System.Speech.Synthesis
// We use execFile with explicit argument arrays so the spoken text cannot be
// interpreted as shell syntax (no injection). On Windows, the text is passed
// via a temp file rather than interpolated into the PowerShell script for the
// same reason.
app.get('/tts', (req, res) => {
  const text = sanitizeTtsText(req.query.text);
  if (!text) {
    return res.status(400).json({ status: 'error', message: 'text param required' });
  }

  const id = crypto.randomBytes(8).toString('hex');
  const wavFile = path.join(os.tmpdir(), `xrng_tts_${id}.wav`);

  const finish = (err) => {
    if (err) {
      console.error('[tts] synth failed:', err.message || err);
      unlinkQuiet(wavFile);
      if (!res.headersSent) {
        res.status(500).json({ status: 'error', message: 'TTS synthesis failed' });
      }
      return;
    }
    res.setHeader('Content-Type', 'audio/wav');
    res.sendFile(wavFile, (sendErr) => {
      unlinkQuiet(wavFile);
      if (sendErr && !res.headersSent) {
        res.status(500).json({ status: 'error', message: 'Failed to send audio' });
      }
    });
  };

  const opts = { timeout: TTS_TIMEOUT_MS, windowsHide: true };

  if (process.platform === 'darwin') {
    // `say` writes LPCM into a .wav container when --data-format is set.
    execFile(
      'say',
      ['-o', wavFile, '--data-format=LEF32@22050', text],
      opts,
      finish,
    );
  } else if (process.platform === 'win32') {
    const txtFile = path.join(os.tmpdir(), `xrng_tts_${id}.txt`);
    fs.writeFile(txtFile, text, 'utf8', (wErr) => {
      if (wErr) return finish(wErr);
      const ps = [
        "Add-Type -AssemblyName System.Speech;",
        "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer;",
        `$s.SetOutputToWaveFile('${wavFile.replace(/'/g, "''")}');`,
        `$txt = [System.IO.File]::ReadAllText('${txtFile.replace(/'/g, "''")}');`,
        "$s.Speak($txt);",
        "$s.Dispose();",
      ].join(' ');
      execFile(
        'powershell.exe',
        ['-NoProfile', '-NonInteractive', '-Command', ps],
        opts,
        (err) => {
          unlinkQuiet(txtFile);
          finish(err);
        },
      );
    });
  } else {
    // Assume Linux / espeak.
    execFile('espeak', ['-w', wavFile, text], opts, finish);
  }
});

app.listen(PORT, () => {
  console.log(`xrnewsglobe-backend listening on http://localhost:${PORT}`);
});
