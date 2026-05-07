require('dotenv').config();
const express = require('express');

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

app.listen(PORT, () => {
  console.log(`xrnewsglobe-backend listening on http://localhost:${PORT}`);
});
