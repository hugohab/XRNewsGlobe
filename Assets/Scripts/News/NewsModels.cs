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

        public HeadlineEntry(string title, string body)
        {
            this.title = title;
            this.body = body;
        }
    }
}
