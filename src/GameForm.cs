using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace BeyondVN
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Fonts.Init();
            Book.Load();
            if (args.Length == 2 && args[0] == "--render") { GameForm.RenderTests(args[1]); return; }
            Audio.Init();
            Application.Run(new GameForm());
            Audio.Shutdown();
        }
    }

    class Choice { public string Label, Sub; public Action Act; public Sfx? Sound; }

    enum BeatKind { Text, Choice }

    class Beat
    {
        public BeatKind Kind;
        public bool IsBook;          // the book's own words (serif) vs Anton (sans)
        public string Speaker;
        public Expr Expr;
        public List<string> Paras;
        public List<Choice> Choices;
        public Action OnDone;
    }

    enum Screen { Title, Game, Ending }

    class Hit { public RectangleF R; public Action A; }

    class GameForm : Form
    {
        // ---- timing
        readonly Timer timer = new Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastTick;
        float t;

        // ---- state
        Screen screen = Screen.Title;
        Aph cur;
        bool atHeights;                                   // reading the closing poem
        readonly HashSet<string> read = new HashSet<string>();
        readonly HashSet<string> kept = new HashSet<string>();          // interludes kept in part IV
        readonly HashSet<int> chaptersSeen = new HashSet<int>();
        readonly Dictionary<string, int> threadCount = new Dictionary<string, int>();
        int maskState;                                    // 0 not offered yet, 1 wearing, 2 refused, 3 taken off
        bool endingSeen;
        int speedIdx = 1;
        static readonly float[] Speeds = { 30, 60, 130, 1e6f };
        static readonly string[] SpeedNames = { "Slow", "Normal", "Fast", "Instant" };

        bool Masked { get { return maskState == 1; } }

        int chapter, shownChapter;
        float chapterFade = 1f;
        float abyss, abyssTarget;

        readonly Queue<Beat> queue = new Queue<Beat>();
        Beat beat;
        List<Page> pages;
        int pageIdx;
        float reveal;
        Expr antonExpr = Expr.Neutral;
        float blinkClock, nextBlink = 3f;

        bool mapOpen, menuOpen, hideUI;
        int mapTab = 1;
        float mapScroll;
        float endingT;

        List<Hit> hits = new List<Hit>();
        PointF mouse;
        float scale = 1, offX, offY;

        Bitmap bgCache;
        float bgStamp = -1;
        int bgChapter = -1;

        readonly Graphics measure;
        readonly string savePath;

        // ---- fonts for UI chrome
        readonly Font fUi, fUiSmall, fUiBold, fName, fTitle, fSub, fBigNum, fMapNum, fMapText, fChoice, fChoiceSub, fEnd, fEndSmall;

        public GameForm()
        {
            Text = "Beyond Good and Evil — a visual novel";
            ClientSize = new Size(1280, 720);
            MinimumSize = new Size(660, 420);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.Black;
            DoubleBuffered = true;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            var bmp = new Bitmap(4, 4);
            measure = Graphics.FromImage(bmp);
            measure.TextRenderingHint = TextRenderingHint.AntiAlias;

            fUi = new Font(Fonts.SansName, 19, GraphicsUnit.Pixel);
            fUiSmall = new Font(Fonts.SansName, 15, GraphicsUnit.Pixel);
            fUiBold = new Font(Fonts.SansName, 20, FontStyle.Bold, GraphicsUnit.Pixel);
            fName = new Font(Fonts.SerifName, 19, FontStyle.Bold, GraphicsUnit.Pixel);
            fTitle = new Font(Fonts.SerifName, 60, FontStyle.Regular, GraphicsUnit.Pixel);
            fSub = new Font(Fonts.SerifName, 24, FontStyle.Italic, GraphicsUnit.Pixel);
            fBigNum = new Font(Fonts.SerifName, 150, FontStyle.Regular, GraphicsUnit.Pixel);
            fMapNum = new Font(Fonts.SerifName, 17, FontStyle.Bold, GraphicsUnit.Pixel);
            fMapText = new Font(Fonts.SansName, 15, GraphicsUnit.Pixel);
            fChoice = new Font(Fonts.SansName, 20, GraphicsUnit.Pixel);
            fChoiceSub = new Font(Fonts.SerifName, 15, FontStyle.Italic, GraphicsUnit.Pixel);
            fEnd = new Font(Fonts.SerifName, 40, GraphicsUnit.Pixel);
            fEndSmall = new Font(Fonts.SerifName, 20, FontStyle.Italic, GraphicsUnit.Pixel);

            savePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BeyondGoodEvilVN", "save.txt");
            LoadSave();

            timer.Interval = 15;
            timer.Tick += (s, e) => Tick();
            timer.Start();
        }

        // =============================================================== save

        static string Join<T>(IEnumerable<T> items) { var l = new List<string>(); foreach (T i in items) l.Add(i.ToString()); return string.Join(",", l.ToArray()); }

        void Save()
        {
            if (testMode) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                var sb = new StringBuilder();
                sb.AppendLine("current=" + (atHeights ? "heights" : cur != null ? cur.Num : ""));
                sb.AppendLine("mask=" + maskState);
                sb.AppendLine("ending=" + (endingSeen ? 1 : 0));
                sb.AppendLine("speed=" + speedIdx);
                sb.AppendLine("music=" + Audio.MusicLevel);
                sb.AppendLine("sound=" + Audio.SfxLevel);
                sb.AppendLine("muted=" + (Audio.Muted ? 1 : 0));
                sb.AppendLine("read=" + Join(read));
                sb.AppendLine("kept=" + Join(kept));
                sb.AppendLine("chapters=" + Join(chaptersSeen));
                var tc = new List<string>();
                foreach (var kv in threadCount) tc.Add(kv.Key + ":" + kv.Value);
                sb.AppendLine("threads=" + string.Join(",", tc.ToArray()));
                File.WriteAllText(savePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception) { /* a failed save must never stop the reading */ }
        }

        void LoadSave()
        {
            try
            {
                if (!File.Exists(savePath)) return;
                foreach (string line in File.ReadAllLines(savePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                    if (k == "current") { if (Book.ByNum.ContainsKey(v)) cur = Book.ByNum[v]; else if (v == "heights") { cur = Book.Aphs[Book.Aphs.Count - 1]; atHeights = true; } }
                    else if (k == "mask") { int.TryParse(v, out maskState); maskState = Math.Max(0, Math.Min(3, maskState)); }
                    else if (k == "ending") endingSeen = v == "1";
                    else if (k == "speed") { int.TryParse(v, out speedIdx); speedIdx = Math.Max(0, Math.Min(3, speedIdx)); }
                    else if (k == "music") { int n; if (int.TryParse(v, out n)) Audio.MusicLevel = Math.Max(0, Math.Min(3, n)); }
                    else if (k == "muted") Audio.Muted = v == "1";
                    else if (k == "sound") { int n; if (int.TryParse(v, out n)) Audio.SfxLevel = Math.Max(0, Math.Min(3, n)); }
                    else if (k == "read") { foreach (string n in v.Split(',')) if (Book.ByNum.ContainsKey(n)) read.Add(n); }
                    else if (k == "kept") { foreach (string n in v.Split(',')) if (Book.ByNum.ContainsKey(n)) kept.Add(n); }
                    else if (k == "chapters") { foreach (string n in v.Split(',')) { int c; if (int.TryParse(n, out c)) chaptersSeen.Add(c); } }
                    else if (k == "threads")
                        foreach (string n in v.Split(','))
                        {
                            int colon = n.LastIndexOf(':'), c;
                            if (colon > 0 && int.TryParse(n.Substring(colon + 1), out c)) threadCount[n.Substring(0, colon)] = c;
                        }
                }
            }
            catch (Exception) { }
        }

        float ReadFraction { get { return read.Count / (float)Book.Aphs.Count; } }
        int Feet { get { return (int)Math.Round(ReadFraction * 6000 / 10) * 10; } }

        string FavouriteThread()
        {
            string best = null; int n = 0;
            foreach (var kv in threadCount) if (kv.Value > n) { n = kv.Value; best = kv.Key; }
            return best;
        }

        // =============================================================== beats

        static Beat Anton(string line)
        {
            int bar = line.IndexOf('|');
            return new Beat
            {
                Kind = BeatKind.Text,
                Speaker = "Anton",
                Expr = (Expr)Enum.Parse(typeof(Expr), line.Substring(0, bar)),
                Paras = new List<string> { line.Substring(bar + 1) },
            };
        }

        void EnqueueAnton(IEnumerable<string> lines, Action after)
        {
            Beat last = null;
            foreach (string l in lines) { last = Anton(l); queue.Enqueue(last); }
            if (last != null) last.OnDone = after;
            else if (after != null) after();
        }

        /// <summary>Runs an action once the queue reaches this point.</summary>
        void EnqueueAction(Action a)
        {
            queue.Enqueue(new Beat { Kind = BeatKind.Text, Paras = null, OnDone = a });
        }

        void Start(Beat b)
        {
            if (b.Kind == BeatKind.Text && b.Paras == null)
            {
                // an action marker: run it and move on
                beat = null;
                if (b.OnDone != null) b.OnDone();
                if (beat == null && queue.Count > 0) Start(queue.Dequeue());
                return;
            }
            beat = b;
            if (b.Kind == BeatKind.Text)
            {
                lastTextBeat = b;
                pages = TextLayout.Paginate(measure, b.Paras, !b.IsBook, 1050, 184);
                pageIdx = 0;
                reveal = 0;
                if (!b.IsBook) antonExpr = b.Expr;
            }
        }

        void StartNext()
        {
            beat = null;
            if (queue.Count > 0) Start(queue.Dequeue());
        }

        void NextBeat()
        {
            Beat done = beat;
            beat = null;
            if (done != null && done.OnDone != null) done.OnDone();
            if (beat == null && queue.Count > 0) Start(queue.Dequeue());
        }

        void Advance()
        {
            if (beat == null || beat.Kind != BeatKind.Text) return;
            if (reveal < pages[pageIdx].Chars) { reveal = 1e9f; return; }
            Audio.Play(Sfx.Click);
            if (pageIdx + 1 < pages.Count) { pageIdx++; reveal = 0; return; }
            NextBeat();
        }

        /// <summary>Takes a choice: its sound (if any), then its action.</summary>
        void Pick(Choice c)
        {
            if (c.Sound.HasValue) Audio.Play(c.Sound.Value);
            c.Act();
        }

        void SetChapter(int c)
        {
            if (c == chapter) return;
            chapter = c;
            chapterFade = 0;
        }

        // =============================================================== flow

        void BeginNew()
        {
            read.Clear(); kept.Clear(); chaptersSeen.Clear(); threadCount.Clear();
            maskState = 0;
            atHeights = false;
            cur = null;
            screen = Screen.Game;
            queue.Clear();
            chapter = shownChapter = 0;
            chapterFade = 1;
            abyss = abyssTarget = 0;
            EnqueueAnton(Script.Intro, null);
            queue.Enqueue(new Beat
            {
                Kind = BeatKind.Choice,
                Choices = new List<Choice> {
                    new Choice { Label = "Read the preface first", Sub = "“Supposing that Truth is a woman—what then?”", Act = ReadPreface },
                    new Choice { Label = "Begin with aphorism 1", Sub = "1   " + Book.Aphs[0].Preview(80), Act = () => EnterAph(Book.Aphs[0]) },
                }
            });
            StartNext();
        }

        void ReadPreface()
        {
            queue.Clear();
            screen = Screen.Game;
            atHeights = false;
            SetChapter(0);
            queue.Enqueue(new Beat
            {
                Kind = BeatKind.Text,
                IsBook = true,
                Speaker = "PREFACE",
                Paras = Book.Preface,
                OnDone = () => { EnqueueAnton(Script.AfterPreface, () => EnterAph(Book.Aphs[0])); }
            });
            StartNext();
        }

        void EnterAph(Aph a) { EnterAph(a, true); }

        /// <summary>pageSound: false when the choice that led here already made its own sound.</summary>
        void EnterAph(Aph a, bool pageSound)
        {
            if (a.Chapter != chapter) Audio.Play(Sfx.Chapter);
            else if (pageSound) Audio.Play(Sfx.Page);
            mapOpen = menuOpen = false;
            screen = Screen.Game;
            atHeights = false;
            queue.Clear();
            beat = null;
            abyssTarget = 0;
            cur = a;
            read.Add(a.Num);
            SetChapter(a.Chapter);

            if (!chaptersSeen.Contains(a.Chapter))
            {
                chaptersSeen.Add(a.Chapter);
                string[] intro;
                if (Script.ChapterIntro.TryGetValue(a.Chapter, out intro)) EnqueueAnton(intro, null);
            }
            Save();

            var book = new Beat { Kind = BeatKind.Text, IsBook = true, Speaker = a.Num, Paras = a.Paras };
            queue.Enqueue(book);

            string[] remarks;
            if (Script.After.TryGetValue(a.Num, out remarks)) EnqueueAnton(remarks, null);

            if (a.Num == "146")
            {
                EnqueueAction(() => { abyssTarget = 1; Audio.Play(Sfx.Abyss); });
                EnqueueAnton(Script.Abyss, () => abyssTarget = 0);
            }

            if (a.Num == "40" && maskState == 0)
            {
                EnqueueAnton(Script.MaskOffer, null);
                queue.Enqueue(MaskChoice(a));
            }
            else if (a.Num == "289")
            {
                if (Masked)
                {
                    EnqueueAnton(Script.UnmaskOffer, null);
                    queue.Enqueue(UnmaskChoice(a));
                }
                else
                {
                    EnqueueAnton(Script.Unmasked289NoMask, null);
                    queue.Enqueue(NavChoice(a));
                }
            }
            else queue.Enqueue(Book.IsInterlude(a) ? InterludeChoice(a) : NavChoice(a));
            StartNext();
        }

        Choice ReadOnChoice(Aph a, string label)
        {
            Aph next = Book.Next(a);
            if (next == null)
                return new Choice { Label = "Climb to the heights", Sub = "From the Heights — the poem that closes the book", Act = StartHeights };
            return new Choice { Label = label, Sub = next.Num + "   " + next.Preview(90), Act = () => EnterAph(next) };
        }

        Beat NavChoice(Aph a)
        {
            var list = new List<Choice>();
            Aph next = Book.Next(a);
            string label = next != null && next.Chapter != a.Chapter ? "Go on to part " + Roman(next.Chapter) : "Read on";
            list.Add(ReadOnChoice(a, label));

            var used = new HashSet<Aph>();
            if (next != null) used.Add(next);
            foreach (string tag in a.Tags)
            {
                if (list.Count >= 3) break;
                Aph target = Book.NextOnThread(a, tag, read, used);
                if (target == null) continue;
                used.Add(target);
                string thread = tag;
                list.Add(new Choice
                {
                    Label = "Follow the thread: " + Book.ThreadName(tag),
                    Sub = target.Num + "   " + target.Preview(90),
                    Act = () =>
                    {
                        int n; threadCount.TryGetValue(thread, out n); threadCount[thread] = n + 1;
                        EnterAph(target);
                    }
                });
            }
            list.Add(new Choice { Label = "Open the index", Sub = "every aphorism, by part", Act = OpenMap });
            return new Beat { Kind = BeatKind.Choice, Choices = list };
        }

        Beat InterludeChoice(Aph a)
        {
            var list = new List<Choice>();
            Aph next = Book.Next(a);
            bool already = kept.Contains(a.Num);
            list.Add(new Choice
            {
                Label = already ? "Kept already — go on" : "Keep it",
                Sound = already ? (Sfx?)null : Sfx.Keep,
                Sub = next != null && next.Chapter == 4 ? "and let the next one come" : "the storm is passing",
                Act = () =>
                {
                    bool first = kept.Count == 0;
                    kept.Add(a.Num);
                    if (first && !already)
                    {
                        queue.Clear();
                        EnqueueAnton(Script.KeptFirst, () => GoAfterInterlude(a, false));
                        StartNext();
                    }
                    else GoAfterInterlude(a, already);
                }
            });
            if (!already)
                list.Add(new Choice { Label = "Let it pass", Sub = next != null ? next.Num + "   " + next.Preview(90) : "", Sound = Sfx.Pass, Act = () => GoAfterInterlude(a, false) });
            if (next != null && next.Chapter == 4)
            {
                Aph out5 = Book.FirstOf[5];
                list.Add(new Choice
                {
                    Label = "Step out of the storm",
                    Sub = "on to part V   " + out5.Num + "   " + out5.Preview(70),
                    Act = () => { queue.Clear(); EnqueueAnton(Script.LeaveStorm, () => EnterAph(out5)); StartNext(); }
                });
            }
            list.Add(new Choice { Label = "Open the index", Sub = "every aphorism, by part", Act = OpenMap });
            return new Beat { Kind = BeatKind.Choice, Choices = list };
        }

        void GoAfterInterlude(Aph a, bool pageSound)
        {
            Aph next = Book.Next(a);
            if (next != null) EnterAph(next, pageSound); else StartHeights();
        }

        Beat MaskChoice(Aph a)
        {
            return new Beat
            {
                Kind = BeatKind.Choice,
                Choices = new List<Choice> {
                    new Choice { Label = "Put on a mask", Sub = "read the rest of the book behind it", Sound = Sfx.MaskOn, Act = () => {
                        maskState = 1; Save();
                        queue.Clear(); EnqueueAnton(Script.MaskOn, null); queue.Enqueue(NavChoice(a)); StartNext(); } },
                    new Choice { Label = "Go barefaced", Sub = "and be misread", Act = () => {
                        maskState = 2; Save();
                        queue.Clear(); EnqueueAnton(Script.MaskRefused, null); queue.Enqueue(NavChoice(a)); StartNext(); } },
                }
            };
        }

        Beat UnmaskChoice(Aph a)
        {
            return new Beat
            {
                Kind = BeatKind.Choice,
                Choices = new List<Choice> {
                    new Choice { Label = "Take off the mask", Sub = "see what is underneath", Sound = Sfx.MaskOff, Act = () => {
                        maskState = 3; Save();
                        queue.Clear(); EnqueueAnton(Script.Unmasked, null); queue.Enqueue(NavChoice(a)); StartNext(); } },
                    new Choice { Label = "Keep it on", Sub = "every word is also a mask", Act = () => {
                        queue.Clear(); EnqueueAnton(Script.KeptMask, null); queue.Enqueue(NavChoice(a)); StartNext(); } },
                }
            };
        }

        void StartHeights()
        {
            mapOpen = menuOpen = false;
            screen = Screen.Game;
            queue.Clear();
            beat = null;
            abyssTarget = 0;
            atHeights = true;
            cur = Book.Aphs[Book.Aphs.Count - 1];
            SetChapter(10);
            Audio.Play(Sfx.Heights);
            Save();
            EnqueueAnton(Script.BeforeHeights, null);
            queue.Enqueue(new Beat { Kind = BeatKind.Text, IsBook = true, Speaker = "HEIGHTS", Paras = Book.Poem });
            EnqueueAnton(Script.AfterPoem(ReadFraction, kept.Count, Masked), ShowEnding);
            StartNext();
        }

        void ShowEnding()
        {
            screen = Screen.Ending;
            endingT = 0;
            endingSeen = true;
            atHeights = false;
            Save();
        }

        static string Roman(int n)
        {
            string[] r = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
            return n >= 0 && n < r.Length ? r[n] : n.ToString();
        }

        void OpenMap()
        {
            mapOpen = true;
            menuOpen = false;
            mapTab = cur != null ? cur.Chapter : 1;
            mapScroll = 0;
            if (cur != null)
            {
                int row = 0;
                foreach (Aph q in Book.Aphs) { if (q == cur) break; if (q.Chapter == mapTab) row++; }
                mapScroll = Math.Max(0, row * 26 - 220);
                ClampMapScroll();
            }
        }

        void ToTitle()
        {
            Save();
            screen = Screen.Title;
            mapOpen = menuOpen = false;
            beat = null;
            queue.Clear();
            chapter = 0;
            chapterFade = 0;
            abyss = abyssTarget = 0;
        }

        void Continue()
        {
            if (cur == null) { BeginNew(); return; }
            if (atHeights) { StartHeights(); return; }
            EnterAph(cur);
        }

        void ToggleFullscreen()
        {
            if (FormBorderStyle == FormBorderStyle.None)
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Normal;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                WindowState = FormWindowState.Maximized;
            }
        }

        /// <summary>The speaker button and M: mute or unmute all sound.</summary>
        void ToggleMute()
        {
            Audio.Muted = !Audio.Muted;
            Save();
        }

        RectangleF muteRect;
        bool muteShown;

        /// <summary>A speaker in the corner: waves when sound is on, a cross when muted.</summary>
        void PaintMuteButton(Graphics g, float x, float y)
        {
            muteRect = new RectangleF(x, y, 36, 36);
            muteShown = true;
            bool hover = muteRect.Contains(mouse);
            bool light = screen == Screen.Game && Light;
            FillRound(g, muteRect, 8, hover ? Color.FromArgb(235, 58, 64, 86) : light ? Color.FromArgb(120, 22, 24, 34) : Color.FromArgb(150, 22, 24, 34));
            using (var p = Round(muteRect, 8)) using (var pen = new Pen(A(Color.FromArgb(243, 211, 139), hover ? 0.9f : 0.35f), 1.5f)) g.DrawPath(pen, p);
            Color ink = Color.FromArgb(hover ? 255 : 215, 243, 238, 230);
            float cx = x + 8, cy = y + 18;
            using (var b = new SolidBrush(ink))
                g.FillPolygon(b, new[] { new PointF(cx, cy - 4), new PointF(cx + 4, cy - 4), new PointF(cx + 10, cy - 9), new PointF(cx + 10, cy + 9), new PointF(cx + 4, cy + 4), new PointF(cx, cy + 4) });
            using (var pen = new Pen(ink, 1.8f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                if (Audio.Muted)
                {
                    g.DrawLine(pen, cx + 14, cy - 5, cx + 22, cy + 5);
                    g.DrawLine(pen, cx + 22, cy - 5, cx + 14, cy + 5);
                }
                else
                {
                    g.DrawArc(pen, cx + 6, cy - 6, 12, 12, -50, 100);
                    g.DrawArc(pen, cx + 3, cy - 11, 22, 22, -50, 100);
                }
            }
        }

        // =============================================================== update

        int musicPlaying = -1;

        void Tick()
        {
            int wantMusic = screen == Screen.Title ? 0 : screen == Screen.Ending ? 10 : chapter;
            if (wantMusic != musicPlaying) { musicPlaying = wantMusic; Audio.PlayMusic(wantMusic); }
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.1, now - lastTick);
            lastTick = now;
            t += dt;

            if (beat != null && beat.Kind == BeatKind.Text && pages != null && pageIdx < pages.Count)
            {
                float speed = Speeds[speedIdx] * (beat.IsBook ? 1f : 0.8f);
                if (reveal < pages[pageIdx].Chars) reveal += speed * dt;
            }

            if (chapterFade < 1)
            {
                chapterFade = Math.Min(1, chapterFade + dt / 1.1f);
                if (chapterFade >= 0.5f) shownChapter = chapter;
            }
            else shownChapter = chapter;

            if (abyss < abyssTarget) abyss = Math.Min(abyssTarget, abyss + dt / 2.5f);
            else if (abyss > abyssTarget) abyss = Math.Max(abyssTarget, abyss - dt / 1.2f);

            blinkClock += dt;
            if (blinkClock > nextBlink) { blinkClock = 0; nextBlink = 2.5f + (float)new Random().NextDouble() * 3f; }

            if (screen == Screen.Ending) endingT += dt;

            Invalidate();
        }

        // =============================================================== input

        PointF ToLogical(Point p) { return new PointF((p.X - offX) / scale, (p.Y - offY) / scale); }

        protected override void OnMouseMove(MouseEventArgs e) { mouse = ToLogical(e.Location); base.OnMouseMove(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            PointF p = ToLogical(e.Location);
            if (e.Button == MouseButtons.Left && muteShown && muteRect.Contains(p)) { ToggleMute(); return; }
            if (screen == Screen.Ending && !mapOpen && !menuOpen) { if (endingT > 3) ToTitle(); return; }
            if (e.Button == MouseButtons.Right) { if (screen == Screen.Game && !mapOpen && !menuOpen) hideUI = !hideUI; return; }
            if (hideUI) { hideUI = false; return; }
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].R.Contains(p)) { hits[i].A(); return; }
            if (screen == Screen.Game && !mapOpen && !menuOpen) Advance();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (mapOpen) { mapScroll -= e.Delta / 120f * 78; ClampMapScroll(); }
        }

        void ClampMapScroll()
        {
            int rows = 0;
            foreach (Aph q in Book.Aphs) if (q.Chapter == mapTab) rows++;
            mapScroll = Math.Max(0, Math.Min(mapScroll, rows * 26 - 520));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            Keys k = e.KeyCode;
            if (k == Keys.F11 || (k == Keys.Enter && e.Alt)) { ToggleFullscreen(); return; }
            if (k == Keys.M) { ToggleMute(); return; }

            if (mapOpen)
            {
                if (k == Keys.Escape || k == Keys.I) mapOpen = false;
                else if (k >= Keys.D1 && k <= Keys.D9) { mapTab = k - Keys.D0; mapScroll = 0; }
                else if (k == Keys.Down || k == Keys.PageDown) { mapScroll += k == Keys.Down ? 26 : 400; ClampMapScroll(); }
                else if (k == Keys.Up || k == Keys.PageUp) { mapScroll -= k == Keys.Up ? 26 : 400; ClampMapScroll(); }
                return;
            }
            if (menuOpen) { if (k == Keys.Escape) menuOpen = false; return; }
            if (screen == Screen.Ending) { if (endingT > 3) ToTitle(); return; }

            if (screen == Screen.Title)
            {
                if (k == Keys.Enter || k == Keys.Space) Continue();
                return;
            }

            if (hideUI) { hideUI = false; return; }
            if (k == Keys.Escape) { menuOpen = true; return; }
            if (k == Keys.H) { hideUI = true; return; }
            if (k == Keys.I) { OpenMap(); return; }
            if ((k == Keys.Back || k == Keys.Left) && cur != null && !atHeights)
            {
                Aph prev = Book.Prev(cur);
                if (prev != null) EnterAph(prev);
                return;
            }
            if (beat != null && beat.Kind == BeatKind.Choice)
            {
                int idx = -1;
                if (k == Keys.Space || k == Keys.Enter || k == Keys.Right) idx = 0;
                else if (k >= Keys.D1 && k <= Keys.D9) idx = k - Keys.D1;
                else if (k >= Keys.NumPad1 && k <= Keys.NumPad9) idx = k - Keys.NumPad1;
                if (idx >= 0 && idx < beat.Choices.Count) Pick(beat.Choices[idx]);
                return;
            }
            if (k == Keys.Space || k == Keys.Enter || k == Keys.Right || k == Keys.PageDown) Advance();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down) return true;
            return base.IsInputKey(keyData);
        }

        // =============================================================== drawing helpers

        static Color A(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(a * 255))), c); }

        static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        void FillRound(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        void Txt(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y, Fonts.Typo);
        }

        float Measure(string s, Font f) { return measure.MeasureString(s, f, PointF.Empty, Fonts.Typo).Width; }

        void TextCentered(Graphics g, string s, Font f, Color c, float cx, float y)
        {
            Txt(g, s, f, c, cx - Measure(s, f) / 2, y);
        }

        string Fit(string s, Font f, float w)
        {
            while (Measure(s, f) > w && s.Length > 4) s = s.Substring(0, s.Length - 5) + "…";
            return s;
        }

        bool Button(Graphics g, RectangleF r, string label, Font f, Action act, bool enabled)
        {
            bool hover = enabled && r.Contains(mouse);
            FillRound(g, r, 10, hover ? Color.FromArgb(235, 58, 64, 86) : Color.FromArgb(200, 22, 24, 34));
            using (var p = Round(r, 10)) using (var pen = new Pen(A(Color.FromArgb(243, 211, 139), hover ? 0.9f : 0.35f), 1.5f)) g.DrawPath(pen, p);
            float w = Measure(label, f);
            Txt(g, label, f, enabled ? Color.FromArgb(243, 238, 230) : Color.FromArgb(120, 120, 120), r.X + (r.Width - w) / 2, r.Y + (r.Height - f.Size * 1.3f) / 2);
            if (enabled) hits.Add(new Hit { R = r, A = () => { Audio.Play(Sfx.Click); act(); } });
            return hover;
        }

        void DrawFigure(Graphics g, string name, RectangleF r) { }

        // =============================================================== paint

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintAll(e.Graphics, ClientSize.Width, ClientSize.Height);
        }

        // --------------------------------------------------------------- test mode: BeyondGoodAndEvil.exe --render <dir>

        bool testMode;

        void Shot(string dir, string name)
        {
            using (var bmp = new Bitmap(1280, 720))
            {
                using (Graphics g = Graphics.FromImage(bmp)) PaintAll(g, 1280, 720);
                bmp.Save(Path.Combine(dir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        void Settle() { chapterFade = 1; shownChapter = chapter; reveal = 1e9f; t += 1; blinkClock = 1; bgChapter = -1; }

        void GoPage(string num, int page)
        {
            EnterAph(Book.ByNum[num]);
            // skip a part's introduction so the shot shows the aphorism
            while (beat != null && !beat.IsBook && beat.Kind == BeatKind.Text) NextBeat();
            pageIdx = Math.Min(page, pages.Count - 1);
            Settle();
        }

        /// <summary>Advance until a choice is showing.</summary>
        void ToChoice() { int guard = 0; while (beat != null && beat.Kind == BeatKind.Text && guard++ < 200) NextBeat(); Settle(); }

        static string AudioStats(string name, float[] b, long ms)
        {
            double peak = 0, sum = 0, seam = 0;
            for (int i = 0; i < b.Length; i++) { double a = Math.Abs(b[i]); if (a > peak) peak = a; sum += b[i] * (double)b[i]; }
            if (b.Length > 1) seam = Math.Abs(b[0] - b[b.Length - 1]);
            return string.Format("{0,-14} {1,6:0.00}s  peak {2:0.000}  rms {3:0.000}  seam {4:0.0000}  {5} ms",
                name, b.Length / (double)Synth.Rate, peak, Math.Sqrt(sum / Math.Max(1, b.Length)), seam, ms);
        }

        public static void RenderTests(string dir)
        {
            Directory.CreateDirectory(dir);
            var f = new GameForm();
            f.testMode = true;
            f.timer.Stop();
            f.cur = null;
            f.read.Clear(); f.kept.Clear(); f.chaptersSeen.Clear(); f.threadCount.Clear();
            f.maskState = 0;

            var log = new StringBuilder();

            // every music loop and sound effect, as WAVs, with levels
            string adir = Path.Combine(dir, "audio");
            Directory.CreateDirectory(adir);
            for (int id = 0; id <= 10; id++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                float[] m = Music.Compose(id);
                Synth.Level(m, .2f, .9f);
                sw.Stop();
                Audio.WriteWav(Path.Combine(adir, "music_" + id.ToString("00") + ".wav"), m);
                log.AppendLine(AudioStats("music " + id, m, sw.ElapsedMilliseconds));
            }
            foreach (Sfx sx in Enum.GetValues(typeof(Sfx)))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                float[] b = SoundFx.Make(sx);
                sw.Stop();
                Audio.WriteWav(Path.Combine(adir, "sfx_" + sx.ToString().ToLower() + ".wav"), b);
                log.AppendLine(AudioStats("sfx " + sx, b, sw.ElapsedMilliseconds));
            }

            // every aphorism must lay out without error
            int totalPages = 0, maxPages = 0; string maxNum = "";
            foreach (Aph a in Book.Aphs)
            {
                var pg = TextLayout.Paginate(f.measure, a.Paras, false, 1050, 184);
                totalPages += pg.Count;
                if (pg.Count > maxPages) { maxPages = pg.Count; maxNum = a.Num; }
            }
            log.AppendLine("aphorisms=" + Book.Aphs.Count + " pages=" + totalPages + " longest=" + maxNum + " (" + maxPages + " pages)");
            log.AppendLine("preface pages=" + TextLayout.Paginate(f.measure, Book.Preface, false, 1050, 184).Count
                + " poem pages=" + TextLayout.Paginate(f.measure, Book.Poem, false, 1050, 184).Count);
            for (int c = 1; c <= 9; c++) log.AppendLine("part " + c + ": " + Book.ChapterTitles[c] + " from " + Book.FirstOf[c].Num);
            foreach (string id in Book.ThreadIds)
            {
                int n = 0; foreach (Aph a in Book.Aphs) if (a.Tags.Contains(id)) n++;
                log.AppendLine("thread " + id + ": " + n);
            }
            foreach (string k in Script.After.Keys) if (!Book.ByNum.ContainsKey(k)) log.AppendLine("script refers to missing aphorism " + k);

            f.screen = Screen.Title; f.Settle(); f.Shot(dir, "01_title");
            f.BeginNew(); f.Settle(); f.Shot(dir, "02_intro");
            f.ToChoice(); f.Shot(dir, "03_start_choice");
            f.ReadPreface(); f.Settle(); f.Shot(dir, "04_preface");
            f.GoPage("1", 0); f.Shot(dir, "05_aph1");
            f.ToChoice(); f.Shot(dir, "06_choice_aph1");
            f.GoPage("40", 0); f.Shot(dir, "07_aph40");
            f.ToChoice(); f.Shot(dir, "08_mask_choice");
            f.beat.Choices[0].Act(); f.Settle(); f.Shot(dir, "09_masked");
            f.GoPage("46", 0); f.Shot(dir, "10_part3");
            f.GoPage("68", 0); f.Shot(dir, "11_interlude");
            f.ToChoice(); f.Shot(dir, "12_interlude_choice");
            f.GoPage("146", 0); f.NextBeat(); f.abyss = 1; f.Settle(); f.Shot(dir, "13_abyss");
            f.abyss = 0;
            f.GoPage("188", 0); f.Shot(dir, "14_part5");
            f.GoPage("207", 0); f.Shot(dir, "15_part6");
            f.GoPage("229", 0); f.Shot(dir, "16_part7");
            f.GoPage("251", 0); f.Shot(dir, "17_part8");
            f.GoPage("260", 0); f.Shot(dir, "18_part9");
            f.GoPage("289", 0); f.ToChoice(); f.Shot(dir, "19_unmask_choice");
            f.GoPage("2", 0); f.OpenMap(); f.Shot(dir, "20_index"); f.mapOpen = false;
            f.GoPage("296", 0); f.ToChoice(); f.Shot(dir, "21_last_choice");
            f.kept.Add("68"); f.kept.Add("153"); f.kept.Add("183");
            f.StartHeights(); f.NextBeat(); f.NextBeat(); f.Settle(); f.Shot(dir, "22_heights_poem");
            f.ShowEnding(); f.endingT = 8; f.Shot(dir, "23_ending");
            f.screen = Screen.Game; f.chapter = 5; f.menuOpen = true; f.Settle(); f.Shot(dir, "24_menu");
            f.menuOpen = false; Audio.Muted = true; f.Settle(); f.Shot(dir, "26_muted"); Audio.Muted = false;
            f.menuOpen = false;
            // clean frame for the store cover: the stage of masks, Anton masked, no text box
            f.GoPage("40", 0); f.maskState = 1; f.antonExpr = Expr.Smile; f.cur = null; f.hideUI = true; f.Settle(); f.Shot(dir, "25_cover_frame");
            f.hideUI = false;
            File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
        }

        void PaintAll(Graphics g, int width, int height)
        {
            g.Clear(Color.Black);
            scale = Math.Min(width / 1280f, height / 720f);
            offX = (width - 1280 * scale) / 2;
            offY = (height - 720 * scale) / 2;
            g.TranslateTransform(offX, offY);
            g.ScaleTransform(scale, scale);
            g.SetClip(new RectangleF(0, 0, 1280, 720));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            hits = new List<Hit>();
            muteShown = false;

            switch (screen)
            {
                case Screen.Title: PaintTitle(g); break;
                case Screen.Game: PaintGame(g); break;
                case Screen.Ending: PaintEnding(g); break;
            }
            if (!mapOpen && !menuOpen && !(screen == Screen.Game && hideUI))
                PaintMuteButton(g, 1224, screen == Screen.Game ? 76 : 20);
            if (mapOpen) PaintMap(g);
            if (menuOpen) PaintMenu(g);
        }

        void PaintBackground(Graphics g)
        {
            if (bgCache == null) bgCache = new Bitmap(1280, 720);
            if (bgChapter != shownChapter || t - bgStamp > 1f / 20f)
            {
                using (Graphics bg = Graphics.FromImage(bgCache))
                {
                    bg.SmoothingMode = SmoothingMode.AntiAlias;
                    bg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    Art.DrawBackground(bg, shownChapter, t, 0);
                }
                bgChapter = shownChapter; bgStamp = t;
            }
            g.DrawImage(bgCache, 0, 0, 1280, 720);
            if (chapterFade < 1)
            {
                float a = chapterFade < 0.5f ? chapterFade * 2 : (1 - chapterFade) * 2;
                using (var b = new SolidBrush(A(Color.Black, a))) g.FillRectangle(b, 0, 0, 1280, 720);
            }
        }

        bool Light { get { return Art.IsLight(shownChapter); } }

        void PaintTitle(Graphics g)
        {
            PaintBackground(g);
            Art.DrawCharacter(g, 1010, Expr.Closed, false, t, 0.9f, 1f, Masked);
            using (var b = new LinearGradientBrush(new RectangleF(0, 0, 840, 720), Color.FromArgb(215, 8, 8, 12), Color.FromArgb(0, 8, 8, 12), 0f))
                g.FillRectangle(b, 0, 0, 840, 720);

            Txt(g, "BEYOND GOOD", fTitle, Color.FromArgb(243, 238, 230), 90, 84);
            Txt(g, "AND EVIL", fTitle, Color.FromArgb(243, 238, 230), 90, 150);
            Txt(g, "Prelude to a Philosophy of the Future — a visual novel", fSub, Color.FromArgb(243, 211, 139), 94, 230);

            float y = 300;
            if (cur != null)
            {
                Button(g, new RectangleF(90, y, 380, 52), "Continue   ·   " + (atHeights ? "the heights" : cur.Num), fChoice, Continue, true);
                y += 64;
            }
            Button(g, new RectangleF(90, y, 380, 52), cur != null ? "Begin anew" : "Begin", fChoice, BeginNew, true); y += 64;
            Button(g, new RectangleF(90, y, 380, 52), "The index", fChoice, OpenMap, true); y += 64;
            Button(g, new RectangleF(90, y, 380, 52), "Quit", fChoice, Close, true); y += 64;

            if (endingSeen) Txt(g, "▲  You have reached the heights.", fChoiceSub, Color.FromArgb(200, 200, 200), 94, y + 8);
            Txt(g, "Text: Friedrich Nietzsche, Beyond Good and Evil (1886); English translation by Helen Zimmern (1906), via Project Gutenberg eBook #4363.",
                fUiSmall, Color.FromArgb(150, 150, 150), 40, 686);
            Txt(g, "F11 fullscreen", fUiSmall, Color.FromArgb(120, 120, 120), 1150, 686);
        }

        void PaintGame(Graphics g)
        {
            PaintBackground(g);
            Color faint = Light ? Color.FromArgb(34, 40, 60, 90) : Color.FromArgb(26, 255, 255, 255);
            if (cur != null && !atHeights && shownChapter == chapter && chapter > 0)
                using (var b = new SolidBrush(faint)) g.DrawString(cur.Num, fBigNum, b, 90, 10, Fonts.Typo);

            Art.DrawAltitude(g, ReadFraction, t, Light);

            bool talking = beat != null && beat.Kind == BeatKind.Text && !beat.IsBook && pages != null && reveal < pages[pageIdx].Chars;
            Art.DrawCharacter(g, 1010, antonExpr, talking, t, 1f, blinkClock, Masked);
            Art.DrawAbyss(g, abyss, t);

            if (hideUI) return;

            // HUD
            Color hud = Light ? Color.FromArgb(50, 66, 90) : Color.FromArgb(220, 222, 222, 230);
            if (!Light)
                using (var b = new LinearGradientBrush(new RectangleF(820, 0, 460, 80), Color.FromArgb(0, 8, 8, 12), Color.FromArgb(150, 8, 8, 12), 0f))
                    g.FillRectangle(b, 821, 0, 459, 80);
            string chap = Art.ChapterNames[Math.Max(0, Math.Min(10, chapter))];
            Txt(g, chap, fUiSmall, hud, 1260 - Measure(chap, fUiSmall), 14);
            string prog = Feet >= 6000 ? "6000 ft beyond man and time" : Feet + " ft of 6000   ·   " + read.Count + " / " + Book.Aphs.Count + " read";
            if (kept.Count > 0) prog += "   ·   " + kept.Count + " kept";
            Txt(g, prog, fUiSmall, hud, 1260 - Measure(prog, fUiSmall), 34);
            string keys = "Space next · I index · ← back · H hide · M mute · Esc menu";
            Txt(g, keys, fUiSmall, Color.FromArgb(Light ? 170 : 110, hud), 1260 - Measure(keys, fUiSmall), 54);

            if (beat == null) return;

            if (beat.Kind == BeatKind.Choice)
            {
                // keep the last text visible behind the choices
                if (pages != null) PaintTextBox(g, null, true);
                PaintChoices(g);
            }
            else PaintTextBox(g, beat, false);
        }

        Beat lastTextBeat;

        void PaintTextBox(Graphics g, Beat b, bool dim)
        {
            if (b == null) b = lastTextBeat;
            if (b == null || pages == null || pages.Count == 0) return;

            var box = new RectangleF(60, 478, 1160, 226);
            FillRound(g, box, 14, Color.FromArgb(dim ? 200 : 242, 14, 16, 24));
            using (var p = Round(box, 14)) using (var pen = new Pen(Color.FromArgb(70, 243, 211, 139), 1.2f)) g.DrawPath(pen, p);

            string name;
            if (!b.IsBook) name = b.Speaker;
            else if (b.Speaker == "PREFACE") name = "PREFACE";
            else if (b.Speaker == "HEIGHTS") name = "FROM THE HEIGHTS";
            else name = "BEYOND GOOD AND EVIL   " + b.Speaker;
            float nw = Measure(name, fName) + 36;
            var plate = new RectangleF(80, 458, nw, 36);
            FillRound(g, plate, 8, b.IsBook ? Color.FromArgb(240, 120, 52, 48) : Color.FromArgb(240, 46, 66, 98));
            Txt(g, name, fName, Color.FromArgb(250, 244, 232), plate.X + 18, plate.Y + 8);

            if (b.IsBook && cur != null && !atHeights && b.Speaker == cur.Num && cur.Tags.Count > 0)
            {
                var names = new List<string>();
                foreach (string tg in cur.Tags) names.Add(Book.ThreadName(tg));
                string tags = string.Join("  ·  ", names.ToArray());
                Txt(g, tags, fChoiceSub, Color.FromArgb(150, 243, 211, 139), plate.Right + 14, plate.Y + 10);
            }

            Page pg = pages[Math.Min(pageIdx, pages.Count - 1)];
            int budget = dim ? int.MaxValue : (int)reveal;
            TextLayout.Draw(g, pg, 95, 506, budget, dim ? Color.FromArgb(140, 243, 238, 230) : Color.FromArgb(243, 238, 230), DrawFigure);

            if (!dim)
            {
                if (pages.Count > 1)
                {
                    string pn = (pageIdx + 1) + " / " + pages.Count;
                    Txt(g, pn, fUiSmall, Color.FromArgb(130, 200, 200, 200), 1196 - Measure(pn, fUiSmall), 680);
                }
                if (reveal >= pg.Chars)
                {
                    float bob = (float)Math.Sin(t * 5) * 3;
                    using (var br = new SolidBrush(Color.FromArgb(220, 243, 211, 139)))
                        g.FillPolygon(br, new[] { new PointF(1190, 660 + bob), new PointF(1206, 660 + bob), new PointF(1198, 670 + bob) });
                }
            }
        }

        void PaintChoices(Graphics g)
        {
            var list = beat.Choices;
            float h = 64, gap = 10, w = 680;
            float total = list.Count * h + (list.Count - 1) * gap;
            float y = 440 - total;
            float x = 520 - w / 2;
            for (int i = 0; i < list.Count; i++)
            {
                var r = new RectangleF(x, y, w, h);
                bool hover = r.Contains(mouse);
                FillRound(g, r, 12, hover ? Color.FromArgb(240, 62, 68, 92) : Color.FromArgb(225, 20, 22, 32));
                using (var p = Round(r, 12)) using (var pen = new Pen(Color.FromArgb(hover ? 230 : 90, 243, 211, 139), 1.5f)) g.DrawPath(pen, p);
                Txt(g, (i + 1).ToString(), fUiBold, Color.FromArgb(160, 243, 211, 139), x + 18, y + 9);
                Txt(g, list[i].Label, fChoice, Color.FromArgb(246, 241, 232), x + 50, y + 8);
                if (!string.IsNullOrEmpty(list[i].Sub))
                    Txt(g, Fit(list[i].Sub, fChoiceSub, w - 70), fChoiceSub, Color.FromArgb(180, 220, 214, 200), x + 50, y + 36);
                Choice c = list[i];
                hits.Add(new Hit { R = r, A = () => Pick(c) });
                y += h + gap;
            }
        }

        void PaintEnding(Graphics g)
        {
            shownChapter = 10;
            Art.DrawBackground(g, 10, t, 0.35f);
            float a1 = Math.Min(1, endingT / 2f), a2 = Math.Max(0, Math.Min(1, (endingT - 1.5f) / 2f)), a3 = Math.Max(0, Math.Min(1, (endingT - 3.5f) / 2f));
            Color ink = Color.FromArgb(30, 40, 56), soft = Color.FromArgb(70, 84, 104);
            TextCentered(g, "Beyond Good and Evil", fEnd, A(ink, a1), 640, 120);
            TextCentered(g, "Friedrich Nietzsche, 1886  ·  translated by Helen Zimmern, 1906", fEndSmall, A(soft, a2), 640, 182);

            float y = 270;
            if (kept.Count > 0)
            {
                TextCentered(g, "Who came up the mountain", fChoice, A(ink, a3), 640, y); y += 40;
                var list = new List<Aph>();
                foreach (Aph a in Book.Aphs) if (kept.Contains(a.Num)) list.Add(a);
                int shown = 0;
                for (int i = 0; i < list.Count && shown < 4; i++, shown++)
                {
                    Aph a = list[i];
                    string s = Fit("“" + a.Preview(110).Trim('"', '\'', '“', '”') + "”  " + a.Num, fEndSmall, 1000);
                    TextCentered(g, s, fEndSmall, A(soft, a3), 640, y); y += 34;
                }
                if (list.Count > 4) { TextCentered(g, "and " + (list.Count - 4) + " more", fUiSmall, A(soft, a3), 640, y + 4); y += 30; }
            }
            else
            {
                TextCentered(g, "No one came up the mountain.", fChoice, A(ink, a3), 640, y); y += 36;
                TextCentered(g, "At midday 'twas, when one became as two.", fEndSmall, A(soft, a3), 640, y); y += 34;
            }

            y = Math.Max(y + 20, 500);
            string fav = FavouriteThread();
            string stats = read.Count + " of " + Book.Aphs.Count + " aphorisms read";
            if (fav != null) stats += "   ·   most followed thread: " + Book.ThreadName(fav);
            TextCentered(g, stats, fUiSmall, A(soft, a3), 640, y); y += 26;
            string mask = maskState == 1 ? "You came down still wearing the mask." : maskState == 3 ? "You took the mask off. Perhaps." : maskState == 2 ? "You read it barefaced." : "";
            if (mask.Length > 0) TextCentered(g, mask, fUiSmall, A(soft, a3), 640, y);
            if (endingT > 3) TextCentered(g, "any key", fUiSmall, A(Color.FromArgb(110, 120, 140), a3), 640, 660);
        }

        void PaintMap(Graphics g)
        {
            using (var b = new SolidBrush(Color.FromArgb(252, 10, 11, 16))) g.FillRectangle(b, 0, 0, 1280, 720);
            Txt(g, "The index", fSub, Color.FromArgb(243, 211, 139), 60, 24);
            Txt(g, "click an aphorism to go there  ·  1–9 switch part  ·  wheel scroll  ·  Esc close", fUiSmall, Color.FromArgb(150, 160, 170), 60, 60);

            for (int i = 1; i <= 9; i++)
            {
                var r = new RectangleF(60 + (i - 1) * 86, 88, 78, 34);
                int tab = i;
                bool on = mapTab == i;
                FillRound(g, r, 8, on ? Color.FromArgb(240, 120, 52, 48) : Color.FromArgb(200, 30, 32, 44));
                TextCentered(g, Roman(i), fMapNum, Color.FromArgb(240, 236, 226), r.X + r.Width / 2, r.Y + 7);
                hits.Add(new Hit { R = r, A = () => { mapTab = tab; mapScroll = 0; } });
            }
            string title = Book.ChapterTitles[mapTab] ?? "";
            Txt(g, title.Substring(0, 1) + title.Substring(1).ToLower(), fUi, Color.FromArgb(200, 210, 214, 222), 60 + 9 * 86 + 10, 93);
            var close = new RectangleF(1120, 88, 100, 34);
            Button(g, close, "Close", fUiSmall, () => mapOpen = false, true);

            var clip = new RectangleF(40, 136, 1200, 570);
            var st = g.Save();
            g.SetClip(clip);
            float y = clip.Y + 6 - mapScroll;
            foreach (Aph p in Book.Aphs)
            {
                if (p.Chapter != mapTab) continue;
                if (y > clip.Bottom) break;
                if (y + 26 >= clip.Y)
                {
                    var row = new RectangleF(50, y, 1180, 25);
                    bool hover = row.Contains(mouse) && clip.Contains(mouse);
                    if (p == cur) FillRound(g, row, 6, Color.FromArgb(120, 120, 52, 48));
                    else if (hover) FillRound(g, row, 6, Color.FromArgb(90, 80, 90, 120));
                    float x = 84;
                    bool seen = read.Contains(p.Num);
                    using (var b = new SolidBrush(seen ? Color.FromArgb(243, 211, 139) : Color.FromArgb(70, 200, 200, 200)))
                        g.FillEllipse(b, x - 20, y + 9, 7, 7);
                    if (kept.Contains(p.Num)) Txt(g, "✦", fMapText, Color.FromArgb(243, 211, 139), x - 40, y + 4);
                    Txt(g, p.Num, fMapNum, Color.FromArgb(seen ? 250 : 180, 240, 234, 222), x, y + 3);
                    float tx = x + 56;
                    var names = new List<string>();
                    foreach (string tg in p.Tags) names.Add(Book.ThreadName(tg));
                    string tags = string.Join(" · ", names.ToArray());
                    float tw = Measure(tags, fChoiceSub);
                    Txt(g, tags, fChoiceSub, Color.FromArgb(130, 243, 211, 139), 1220 - tw, y + 5);
                    string pv = Fit(p.Preview(160), fMapText, 1220 - tw - 24 - tx);
                    Txt(g, pv, fMapText, Color.FromArgb(seen ? 200 : 140, 210, 214, 222), tx, y + 5);
                    Aph target = p;
                    if (clip.Contains(new PointF(row.X + 1, Math.Max(row.Y, clip.Y) + 1)))
                        hits.Add(new Hit { R = RectangleF.Intersect(row, clip), A = () => EnterAph(target) });
                }
                y += 26;
            }
            g.Restore(st);
        }

        void PaintMenu(Graphics g)
        {
            using (var b = new SolidBrush(Color.FromArgb(200, 6, 6, 10))) g.FillRectangle(b, 0, 0, 1280, 720);
            TextCentered(g, "Paused", fSub, Color.FromArgb(243, 211, 139), 640, 150);
            float y = 190, x = 640 - 190, h = 46, step = 55;
            Button(g, new RectangleF(x, y, 380, h), "Resume", fChoice, () => menuOpen = false, true); y += step;
            Button(g, new RectangleF(x, y, 380, h), "The index", fChoice, OpenMap, true); y += step;
            Button(g, new RectangleF(x, y, 380, h), "Text speed:  " + SpeedNames[speedIdx], fChoice, () => { speedIdx = (speedIdx + 1) % 4; Save(); }, true); y += step;
            Button(g, new RectangleF(x, y, 380, h), "Music:  " + Audio.LevelNames[Audio.MusicLevel], fChoice, () => { Audio.MusicLevel = (Audio.MusicLevel + 1) % 4; Save(); }, Audio.Enabled || testMode); y += step;
            Button(g, new RectangleF(x, y, 380, h), "Sound effects:  " + Audio.LevelNames[Audio.SfxLevel], fChoice, () => { Audio.SfxLevel = (Audio.SfxLevel + 1) % 4; Save(); }, Audio.Enabled || testMode); y += step;
            Button(g, new RectangleF(x, y, 380, h), "Fullscreen  (F11)", fChoice, ToggleFullscreen, true); y += step;
            Button(g, new RectangleF(x, y, 380, h), "Save and return to title", fChoice, ToTitle, true); y += step;
            Button(g, new RectangleF(x, y, 380, h), "Quit", fChoice, () => { Save(); Close(); }, true);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (screen == Screen.Game) Save();
            base.OnFormClosing(e);
        }
    }
}
