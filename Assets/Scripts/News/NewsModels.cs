using System;

namespace XRNewsGlobe.News
{
    [Serializable]
    public class NewsSource
    {
        public string id;
        public string name;
    }

    [Serializable]
    public class Article
    {
        public NewsSource source;
        public string author;
        public string title;
        public string description;
        public string url;
        public string urlToImage;
        public string publishedAt;
        public string content;
    }

    [Serializable]
    public class NewsResponse
    {
        public string status;
        public int totalResults;
        public Article[] articles;
        public string code;
        public string message;
    }

    [Serializable]
    public struct HeadlineEntry
    {
        public string title;
        public string body;
        public string url;

        public HeadlineEntry(string title, string body, string url)
        {
            this.title = title;
            this.body = body;
            this.url = url;
        }
    }

    [Serializable]
    public class ArticleExtract
    {
        public string title;
        public string textContent;
        public string excerpt;
    }
}
