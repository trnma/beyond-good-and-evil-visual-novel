using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BeyondVN
{
    /// <summary>One numbered aphorism of Beyond Good and Evil.</summary>
    class Aph
    {
        public string Num;          // "40", "65A"
        public int Index;           // position in reading order
        public int Chapter;         // 1..9
        public List<string> Paras = new List<string>();
        public List<string> Tags = new List<string>();   // thread ids, strongest first

        public string Preview(int max)
        {
            string s = Paras.Count > 0 ? Paras[0] : "";
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '\x0e' || c == '\x0f') continue;
                sb.Append(c == '\n' ? ' ' : c);
            }
            s = sb.ToString().Trim();
            return s.Length > max ? s.Substring(0, max - 1) + "…" : s;
        }

        public int Words
        {
            get { int n = 0; foreach (string p in Paras) n += p.Split(' ').Length; return n; }
        }
    }

    /// <summary>Loads the embedded Zimmern text produced by tools/convert_bge.py.</summary>
    static class Book
    {
        public static readonly List<Aph> Aphs = new List<Aph>();
        public static readonly Dictionary<string, Aph> ByNum = new Dictionary<string, Aph>();
        public static readonly List<string> Preface = new List<string>();
        public static readonly List<string> Poem = new List<string>();
        public static readonly string[] ChapterTitles = new string[10];
        public static readonly Dictionary<int, Aph> FirstOf = new Dictionary<int, Aph>();

        /// <summary>Thread ids (as written by the converter) and how the game names them.</summary>
        public static readonly string[] ThreadIds = {
            "masks", "truth", "god", "morals", "free spirits", "power",
            "philosophers", "knowledge", "suffering", "rank", "peoples", "women" };
        public static readonly string[] ThreadNames = {
            "Masks", "Truth", "God", "Morals", "Free spirits", "Will to power",
            "Philosophers", "Knowledge", "Suffering and pity", "Rank", "Peoples", "Woman" };

        public static string ThreadName(string id)
        {
            int i = Array.IndexOf(ThreadIds, id);
            return i < 0 ? id : ThreadNames[i];
        }

        public static void Load()
        {
            string text;
            using (Stream s = typeof(Book).Assembly.GetManifestResourceStream("bge_en.txt"))
            using (var r = new StreamReader(s, Encoding.UTF8))
                text = r.ReadToEnd();

            List<string> target = null;
            int chapter = 0;
            var buf = new List<string>();
            Action flush = () =>
            {
                if (buf.Count > 0 && target != null) target.Add(string.Join("\n", buf.ToArray()));
                buf.Clear();
            };

            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                if (target == null && raw.StartsWith("#")) continue;
                if (raw == "@PREFACE") { flush(); target = Preface; continue; }
                if (raw == "@POEM") { flush(); target = Poem; continue; }
                if (raw.StartsWith("@CH "))
                {
                    flush();
                    int bar = raw.IndexOf('|');
                    chapter = int.Parse(raw.Substring(4, bar - 4));
                    ChapterTitles[chapter] = raw.Substring(bar + 1);
                    target = null;
                    continue;
                }
                if (raw.StartsWith("@A "))
                {
                    flush();
                    int bar = raw.IndexOf('|');
                    var a = new Aph { Num = raw.Substring(3, bar - 3), Chapter = chapter, Index = Aphs.Count };
                    foreach (string tg in raw.Substring(bar + 1).Split(','))
                        if (tg.Length > 0) a.Tags.Add(tg);
                    Aphs.Add(a);
                    ByNum[a.Num] = a;
                    if (!FirstOf.ContainsKey(chapter)) FirstOf[chapter] = a;
                    target = a.Paras;
                    continue;
                }
                if (raw.Length == 0) flush(); else buf.Add(raw);
            }
            flush();
        }

        public static Aph Next(Aph a) { return a.Index + 1 < Aphs.Count ? Aphs[a.Index + 1] : null; }
        public static Aph Prev(Aph a) { return a.Index > 0 ? Aphs[a.Index - 1] : null; }

        /// <summary>The next aphorism after a on the same thread, preferring unread ones; wraps around the book.</summary>
        public static Aph NextOnThread(Aph a, string thread, ICollection<string> read, ICollection<Aph> skip)
        {
            Aph fallback = null;
            for (int k = 1; k < Aphs.Count; k++)
            {
                Aph b = Aphs[(a.Index + k) % Aphs.Count];
                if (!b.Tags.Contains(thread) || skip.Contains(b)) continue;
                if (!read.Contains(b.Num)) return b;
                if (fallback == null) fallback = b;
            }
            return fallback;
        }

        public static bool IsInterlude(Aph a) { return a != null && a.Chapter == 4; }
    }
}
