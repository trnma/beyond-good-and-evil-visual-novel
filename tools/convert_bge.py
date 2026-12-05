"""Convert Project Gutenberg eBook #4363 (EPUB) into data/bge_en.txt for the game.

Usage:  python -I tools/convert_bge.py source_text/pg4363.epub data/bge_en.txt

Output format (UTF-8, LF):
    # comment lines
    @PREFACE                      preface paragraphs follow
    @CH 1|PREJUDICES OF PHILOSOPHERS
    @A 1|truth,philosophers       an aphorism number and its thread tags
    paragraph                     paragraphs are separated by blank lines;
    paragraph                     a newline inside a paragraph is a hard line break
    @POEM                         "From the Heights", one stanza per paragraph
    \x0e ... \x0f                 italic run

This edition prints the original italics in CAPITALS. The converter turns them
back into italics: a capitalised word becomes lower case (or keeps its capital
at the start of a sentence, or when the book only ever writes it capitalised,
like German or Europe). Uses only the standard library.
"""
import html
import re
import sys
import zipfile
from collections import Counter
from html.parser import HTMLParser

IT_ON, IT_OFF = "\x0e", "\x0f"


class Blocks(HTMLParser):
    """Collects (kind, text) blocks: ('h2', title), ('p', text), ('pre', text)."""

    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.out = []
        self.stack = []
        self.buf = None
        self.kind = None
        self.italic = 0
        self.in_footer = False

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if a.get("id") == "pg-footer":
            self.in_footer = True
        if self.in_footer:
            return
        if tag in ("h2", "p") and self.buf is None:
            self.buf, self.kind = [], tag
        elif tag == "div" and "pgmonospaced" in (a.get("class") or "") and self.buf is None:
            self.buf, self.kind = [], "pre"
        elif tag == "br" and self.buf is not None:
            self.buf.append("\n")
        elif tag == "i" and self.buf is not None:
            self.buf.append(IT_ON)
        self.stack.append(tag)

    def handle_startendtag(self, tag, attrs):
        if tag == "br" and self.buf is not None and not self.in_footer:
            self.buf.append("\n")

    def handle_endtag(self, tag):
        if self.in_footer:
            return
        if tag == "i" and self.buf is not None:
            self.buf.append(IT_OFF)
        if self.buf is not None and (
            (tag == self.kind) or (self.kind == "pre" and tag == "div")
        ):
            self.out.append((self.kind, "".join(self.buf)))
            self.buf = self.kind = None

    def handle_data(self, data):
        if self.buf is not None and self.kind == "pre":
            # in the verse only <br/> breaks a line; source newlines are layout
            self.buf.append(data.replace("\r", "").replace("\n", ""))
        elif self.buf is not None:
            self.buf.append(data)


def norm_prose(s):
    s = s.replace("\r", "")
    s = re.sub(r"[ \t\n]+", " ", s).strip()
    s = s.replace(IT_ON + " ", " " + IT_ON).replace(" " + IT_OFF, IT_OFF + " ")
    return s


# words the e-text capitalised that must keep a capital even mid-sentence
ALWAYS_TITLE = {"june", "god", "german", "germans", "europe", "european", "english", "french", "christian", "christianity", "jews", "jew"}

ROMAN = re.compile(r"^(?=[IVXLC])M*(C[MD]|D?C{0,3})(X[CL]|L?X{0,3})(I[XV]|V?I{0,3})$")
CAPS = re.compile(r"[A-Z][A-Z'’\-]*[A-Z]|(?<![A-Za-z])A(?= [A-Z][A-Z'’\-]*[A-Z])")
WORD = re.compile(r"[A-Za-z][a-z'’\-]*")


def word_forms(texts):
    """How often each word appears lower-case vs Capitalised in mid-sentence."""
    lower, title = Counter(), Counter()
    for t in texts:
        for m in re.finditer(r"(?<=[a-z,;] )([A-Za-z][a-z'’\-]+)", t):
            w = m.group(1)
            (title if w[0].isupper() else lower)[w.lower()] += 1
    return lower, title


def sentence_start(s, i):
    j = i - 1
    while j >= 0 and s[j] in " \"'“‘([" + IT_ON + IT_OFF:
        j -= 1
    if j < 0:
        return True
    if s[j] in ".!?:":
        return True
    # "12. WHAT ..." - the aphorism number
    return False


def restore_italics(s, lower, title):
    out, pos = [], 0
    for m in CAPS.finditer(s):
        w = m.group(0)
        if w == "I" or ROMAN.match(w) and len(w) <= 4 and w not in ("CL", "LI", "MIX", "DID", "DIM", "MID", "CIVIL", "LIVID", "VIVID"):
            continue
        out.append(s[pos:m.start()])
        key = w.lower()
        if key in ALWAYS_TITLE or (title[key] > 0 and lower[key] == 0):
            rep = "-".join(p[:1] + p[1:].lower() for p in w.split("-"))
        elif sentence_start(s, m.start()):
            rep = w[:1] + w[1:].lower()
        else:
            rep = key
        out.append(IT_ON + rep + IT_OFF)
        pos = m.end()
    out.append(s[pos:])
    r = "".join(out)
    # join neighbouring italic words into one run
    r = re.sub(IT_OFF + r"([ ,;:\-—]+)" + IT_ON, r"\1", r)
    return r


# ------------------------------------------------------------------ threads

THREADS = [
    ("masks", r"\bmasks?\b|\bconceal|\bdisguis|\bhid(e|den|es|ing)\b|\bveil|\bsurface|\bcloak|\bactor"),
    ("truth", r"\btruth|\buntruth|\blie\b|\blies\b|\blying\b|\bdecept|\bdeceiv|\berror|\bfalse|\bappearance|\billusion"),
    ("god", r"\bgods?\b|\breligio|\bchristian|\bsaint|\bchurch|\bpriest|\bfaith\b|\bpious|\bpiety|\bbelief in god|\bjesus|\bthe cross\b|\bascetic"),
    ("morals", r"\bmoral|\bvirtue|\bconscience|\bevil\b|\bsin\b|\bsins\b|\bguilt|\bduty\b"),
    ("free spirits", r"\bfree spirit|\bfree-spirit|\bindependen|\bsolitude|\bsolitary|\blonel|\bhermit|\bfriend"),
    ("power", r"\bwill to power|\bpower\b|\bcommand|\bobey|\bobedien|\bstrength|\bdomina|\bmaster"),
    ("philosophers", r"\bphilosoph"),
    ("knowledge", r"\bknowledge|\bscien|\bscholar|\bthe learned|\bobjective|\bskeptic"),
    ("suffering", r"\bsuffer|\bpain\b|\bpity\b|\bsympath|\bcruel|\bmisfortune"),
    ("rank", r"\bnoble|\bnobility|\brank\b|\baristocra|\bherd\b|\bslave|\bvulgar|\bcommon\b|\bdistinction"),
    ("peoples", r"\bgerman|\benglish|\bfrench|\beurope|\bjews?\b|\bnation|\brussia|\bitalian"),
    ("women", r"\bwom[ae]n\b|\bfemale|\bfeminin|\bsexes\b|\bthe sex\b"),
]
THREAD_RE = [(n, re.compile(p, re.I)) for n, p in THREADS]


def tags_for(text):
    words = max(1, len(text.split()))
    scored = []
    for name, rx in THREAD_RE:
        n = len(rx.findall(text))
        if n == 0:
            continue
        # short aphorisms need one hit; long ones need a few per 400 words
        need = 1 if words < 120 else 1 + words // 400
        if n >= need:
            scored.append((n / (words ** 0.5), name))
    scored.sort(reverse=True)
    return [n for _, n in scored[:3]]


# ------------------------------------------------------------------ main

def main(src, dst):
    with zipfile.ZipFile(src) as z:
        names = sorted(n for n in z.namelist() if re.search(r"-h-\d+\.htm\.html$", n))
        names.sort(key=lambda n: int(re.search(r"-h-(\d+)\.htm", n).group(1)))
        blocks = []
        for n in names:
            p = Blocks()
            p.feed(z.read(n).decode("utf-8"))
            blocks.extend(p.out)

    # ---- structure
    preface, chapters, poem = [], [], []
    section = None
    aph = None
    for kind, raw in blocks:
        if kind == "h2":
            title = norm_prose(raw)
            if title == "PREFACE":
                section = "preface"
            elif title.startswith("CHAPTER"):
                m = re.match(r"CHAPTER ([IVX]+)\. (.*)", title)
                chapters.append({"num": len(chapters) + 1, "title": m.group(2), "aph": []})
                section = "chapter"
            elif title == "FROM THE HEIGHTS":
                section = "poem"
            else:
                section = None
            continue
        if section == "poem" and kind == "pre":
            poem.append(raw)
            continue
        if kind != "p":
            continue
        text = norm_prose(raw)
        if not text or text.startswith("[ ]"):
            continue
        if section == "preface":
            preface.append(text)
        elif section == "chapter":
            m = re.match(r"^(\d+A?)\.(?: |(?=—))(.*)$", text)
            if m:
                aph = {"num": m.group(1), "paras": [m.group(2)]}
                chapters[-1]["aph"].append(aph)
            elif aph is not None:
                aph["paras"].append(text)
            else:
                raise SystemExit("text before the first aphorism: " + text[:60])

    # the preface is signed; keep the signature as its own short paragraph
    # ---- italics
    every = preface + [p for c in chapters for a in c["aph"] for p in a["paras"]]
    lower, title = word_forms(every)
    fix = lambda s: restore_italics(s, lower, title)
    preface = [fix(p) for p in preface]
    for c in chapters:
        for a in c["aph"]:
            a["paras"] = [fix(p) for p in a["paras"]]

    # ---- poem: stanzas, centred short lines keep a small indent
    stanzas = []
    for raw in poem:
        cur = []
        for line in raw.replace("\r", "").split("\n"):
            s = line.rstrip()
            if not s.strip():
                if cur:
                    stanzas.append(cur)
                    cur = []
                continue
            if re.match(r"^\s*\d+\.\s*$", s):
                cur = [s.strip()]
                continue
            indent = len(s) - len(s.lstrip())
            s = s.strip()
            cur.append((" " * 8 + " " + s) if indent > 12 else s)
        if cur:
            stanzas.append(cur)
    stanzas = [s for s in stanzas if not (len(s) == 1 and re.match(r"^\d+\.$", s[0]))]

    # ---- write
    total = sum(len(c["aph"]) for c in chapters)
    out = [
        "# Beyond Good and Evil, Friedrich Nietzsche (1886).",
        "# English translation by Helen Zimmern (1906); \"From the Heights\" translated by L. A. Magnus.",
        "# From Project Gutenberg eBook #4363. Italics restored from the e-text's capitals by tools/convert_bge.py.",
        "@PREFACE",
    ]
    for p in preface:
        out += [p, ""]
    for c in chapters:
        out.append("@CH %d|%s" % (c["num"], c["title"]))
        for a in c["aph"]:
            plain = " ".join(a["paras"]).replace(IT_ON, "").replace(IT_OFF, "")
            out.append("@A %s|%s" % (a["num"], ",".join(tags_for(plain))))
            for p in a["paras"]:
                out += [p, ""]
    out.append("@POEM")
    for s in stanzas:
        out += ["\n".join(s), ""]
    with open(dst, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out).rstrip() + "\n")

    counts = Counter(t for c in chapters for a in c["aph"]
                     for t in tags_for(" ".join(a["paras"]).replace(IT_ON, "").replace(IT_OFF, "")))
    print("chapters=%d aphorisms=%d preface=%d stanzas=%d" % (len(chapters), total, len(preface), len(stanzas)))
    print("per chapter:", [len(c["aph"]) for c in chapters])
    print("threads:", dict(counts.most_common()))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
