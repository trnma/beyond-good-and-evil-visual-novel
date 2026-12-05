using System.Collections.Generic;

namespace BeyondVN
{
    /// <summary>
    /// Anton's remarks. These are original lines written for the game; the book
    /// itself is shown in Helen Zimmern's 1906 translation, unaltered.
    /// Format: "Expr|text".
    /// </summary>
    static class Script
    {
        public static readonly string[] Intro = {
            "Neutral|Another book left on the desk. Beyond Good and Evil. Prelude to a Philosophy of the Future.",
            "Think|No story and no system. Two hundred and ninety-six numbered pieces in nine parts, and a poem at the end.",
            "Puzzled|The numbers don't branch like the last book's. They just run on. So I'll have to find my own way through.",
            "Smile|I can read straight on, or follow a thread when one catches me. Masks, truth, God, power... they keep coming back.",
        };

        public static readonly string[] AfterPreface = {
            "Smile|Supposing truth is a woman, and the philosophers courted her badly. He opens with a joke and a provocation at once.",
            "Serious|And he calls Platonism the worst error of all: the pure spirit and the good in itself. That's what this book wants to get beyond.",
        };

        /// <summary>Said the first time a part is entered, before its first aphorism.</summary>
        public static readonly Dictionary<int, string[]> ChapterIntro = new Dictionary<int, string[]>
        {
            { 1, new[] { "Neutral|Part one. Prejudices of philosophers. He's going to put the philosophers themselves under the microscope." } },
            { 2, new[] { "Think|The free spirit. I think this is the part where he talks about himself, while pretending not to." } },
            { 3, new[] { "Serious|The religious mood. Not whether God exists. What believing does to the person who believes." } },
            { 4, new[] {
                "Puzzled|Apophthegms and interludes. A hundred and twenty-five short ones in a row. They come down like hail.",
                "Think|I can't hold on to all of them. I'll keep the ones that hit me and let the rest pass." } },
            { 5, new[] { "Serious|The natural history of morals. Morals described like the habits of an animal. The animal is us." } },
            { 6, new[] { "Neutral|We scholars. The difference between someone who knows a lot and someone who decides what knowing is for." } },
            { 7, new[] { "Think|Our virtues. Whose virtues? Ours, the modern ones, the ones we're proud of. I suspect he isn't going to be kind about them." } },
            { 8, new[] { "Neutral|Peoples and countries. The Germans, the English, the French, the Jews. This is the part of the book that has aged worst. I'll read it as it is." } },
            { 9, new[] { "Serious|What is noble? The last part. The question the whole book has been circling." } },
        };

        // ---- the mask (40, 289)

        public static readonly string[] MaskOffer = {
            "Think|Everything profound loves a mask. And a profound spirit gets a mask whether it wants one or not, because everyone keeps misreading it.",
        };
        public static readonly string[] MaskOn = {
            "Smile|Then I'll read the rest of it behind one. Let the book wonder who's reading.",
        };
        public static readonly string[] MaskRefused = {
            "Serious|No. I'd rather be misread with my own face.",
        };
        public static readonly string[] UnmaskOffer = {
            "Think|Every philosophy hides another philosophy, every word is a mask. Then what's this on my face?",
        };
        public static readonly string[] Unmasked = {
            "Puzzled|I take it off. My face feels just the same underneath.",
            "Smile|...Or that's just the next mask.",
        };
        public static readonly string[] KeptMask = {
            "Closed|I'll keep it. He wouldn't take his off either.",
        };
        public static readonly string[] Unmasked289NoMask = {
            "Think|I never put one on. But he'd say the face is a mask too.",
        };

        // ---- the abyss (146)

        public static readonly string[] Abyss = {
            "Sad|...",
            "Serious|I looked too long. Something looked back.",
        };

        // ---- interludes

        public static readonly string[] KeptFirst = { "Smile|That one I'll keep." };
        public static readonly string[] LeaveStorm = { "Neutral|Enough hail. I step out of it, into part five." };

        // ---- the heights

        public static readonly string[] BeforeHeights = {
            "Closed|“Alas! what are you, after all, my written and painted thoughts!” He watches his own thoughts fade while he's still writing them down.",
            "Neutral|And then, after the last aphorism, there's a poem. He's waiting on a mountain for his friends.",
        };

        public static string[] AfterPoem(float fraction, int kept, bool masked)
        {
            var l = new List<string>();
            if (fraction >= 0.95f) l.Add("Smile|I read every one. Six thousand feet up, beyond man and time.");
            else if (fraction >= 0.5f) l.Add("Neutral|I didn't read all of it. I don't think he'd want me to. He wrote for the few who skip to what concerns them.");
            else l.Add("Think|I only read a little of it, and climbed anyway. Maybe the mountain was always this close.");
            if (kept > 0) l.Add("Smile|The friends who came weren't the ones I expected. They were the sentences I kept.");
            else l.Add("Sad|I kept none of the interludes. Nobody came up the mountain. Then, at midday, one became two.");
            l.Add(masked ? "Closed|I'm still wearing the mask. Up here nobody asks to see behind it." : "Closed|Light and dark were one that morning. Neither good nor evil, just midday.");
            return l.ToArray();
        }

        /// <summary>Remarks after particular aphorisms.</summary>
        public static readonly Dictionary<string, string[]> After = new Dictionary<string, string[]>
        {
            // I
            { "1", new[] { "Think|Not 'what is true?' but 'why do we want truth at all?' Why not untruth? He turns the question around on the one asking it." } },
            { "2", new[] { "Puzzled|What if good things are made of bad things? What if they're the same thing? He calls himself a philosopher of 'perhaps'." } },
            { "4", new[] { "Serious|A false judgement isn't an objection to it. The only question is whether it helps life. That's... a dangerous sentence." } },
            { "6", new[] { "Smile|Every great philosophy is its author's confession. An involuntary memoir. Then this book is too." } },
            { "9", new[] { "Smile|'Live according to nature,' say the Stoics. As if nature could be anything but wasteful and indifferent. They wrote their morality into nature and then read it back out." } },
            { "11", new[] { "Smile|How are synthetic judgements a priori possible? 'By means of a means.' That's how sleeping pills work: they have a sleeping power." } },
            { "13", new[] { "Think|A living thing doesn't want to survive, first of all. It wants to discharge its strength. Surviving is a side effect." } },
            { "16", new[] { "Puzzled|'I think.' He says three or four assumptions are hiding in those two words. That there's an I. That it's what does the thinking." } },
            { "17", new[] { "Think|A thought comes when it wants to, not when I want it to. That's true. I can't make one come." } },
            { "19", new[] { "Puzzled|Willing isn't one thing. It's commanding and obeying at once, inside the same body, and calling the whole thing 'I'." } },
            { "21", new[] { "Neutral|Free will and unfree will are both mythology. What's real is strong wills and weak wills." } },
            { "22", new[] { "Smile|Nature's laws are an interpretation too, he says. Someone will say that's just an interpretation. 'Well, so much the better.'" } },
            { "23", new[] { "Serious|Psychology as the queen of the sciences. Diving deeper than anyone dared. He sounds like he's going down in a diving bell." } },
            { "25", new[] { "Sad|Don't suffer for the truth. Being a martyr spoils the philosopher. He'd rather we go away and hide." } },
            // II
            { "26", new[] { "Think|The rare man wants a citadel where he's free of the crowd. But the one who studies people has to go down among them again." } },
            { "29", new[] { "Serious|Independence is for very few. Whoever tries it without having to walks into a labyrinth." } },
            { "34", new[] { "Think|There'd be no life at all without perspective. Why does the world that concerns us have to be anything but a fiction?" } },
            { "36", new[] { "Serious|The world seen from inside, he says, would be will to power and nothing else. He calls it an experiment. It sounds like a conclusion." } },
            { "39", new[] { "Neutral|No one should believe something because it makes people happy or good. Truth and happiness are not on the same side by contract." } },
            { "41", new[] { "Think|Don't cling to a person, a country, pity, a science. Not even to your own detachment. You have to keep yourself." } },
            { "42", new[] { "Smile|A new kind of philosopher is coming. He names them attempters. People who try things." } },
            { "43", new[] { "Smile|'My opinion is my opinion: another person has not easily a right to it.' And no good is common. What's common is cheap." } },
            { "44", new[] { "Serious|The free spirits are not the levellers who want everyone equal and comfortable. He wants that clear before he goes on." } },
            // III
            { "45", new[] { "Think|He'd like to go hunting in the human soul. But he needs helpers, and they don't exist yet." } },
            { "46", new[] { "Serious|The early Christians sacrificed their own minds. 'God on the cross.' He's saying it was horrible to them too, at first." } },
            { "53", new[] { "Puzzled|Why atheism today? The father in God has been refuted. So has the judge. But the religious instinct is still growing." } },
            { "55", new[] { "Sad|A ladder of religious cruelty. First people sacrificed people, then their own instincts, and at the end they sacrificed God himself to nothingness." } },
            { "56", new[] { "Think|He wants someone who doesn't just put up with the world. Someone who wants it again. Da capo. All of it, from the start." } },
            { "62", new[] { "Serious|Religion kept alive too many who should have perished, he says. That's cold. I don't like the man who'd write it. I keep reading." } },
            // IV
            { "68", new[] { "Smile|'I did that,' says my memory. 'I cannot have done that,' says my pride. Eventually, memory gives way." } },
            { "73", new[] { "Think|Reach your ideal and you're already past it." } },
            { "78", new[] { "Smile|Even despising yourself, you respect yourself as the one who despises." } },
            { "94", new[] { "Smile|Maturity: to get back the seriousness you had as a child at play." } },
            { "108", new[] { "Serious|There are no moral phenomena, only moral interpretations of phenomena. The whole book in one line." } },
            { "129", new[] { "Smile|The devil has the widest view of God. That's why he keeps his distance from him." } },
            { "146", new string[0] },
            { "152", new[] { "Think|Where there's a tree of knowledge, there's always a paradise. Not where you'd expect." } },
            { "153", new[] { "Closed|What is done out of love always happens beyond good and evil." } },
            { "156", new[] { "Serious|Madness is rare in individuals. In groups, parties, nations and ages it's the rule." } },
            { "157", new[] { "Sad|He means it, I think. That thought got him through bad nights. I'm glad it was only a thought." } },
            { "160", new[] { "Think|You love your knowledge less once you've told someone." } },
            { "168", new[] { "Puzzled|Christianity gave Eros poison. He didn't die. He turned into a vice." } },
            { "175", new[] { "Think|In the end we love our desire, not the thing desired." } },
            { "183", new[] { "Sad|Not that you lied to me, but that I can't believe you any more. That's what hurts." } },
            // V
            { "186", new[] { "Neutral|Philosophers wanted to ground morality. He thinks they never looked at it properly first. Collect it, describe it, like a naturalist." } },
            { "188", new[] { "Think|Every morality is a long constraint, a tyranny against nature. But the constraint is what made anything worth having. Like rhyme in a poem." } },
            { "191", new[] { "Puzzled|Instinct or reason? Socrates pretended to side with reason, and secretly followed instinct. Plato was more innocent." } },
            { "195", new[] { "Serious|The slave revolt in morals. He means the moment 'poor' and 'weak' were made to mean 'good'. He'll come back to this." } },
            { "199", new[] { "Neutral|People have obeyed for as long as there have been people. So the urge to obey is bred in, the way a conscience is." } },
            { "201", new[] { "Serious|Fear is the mother of morals. Whatever lifts one person above the herd starts to look evil." } },
            { "202", new[] { "Serious|Herd-animal morality. He says it out loud, and knows how it sounds." } },
            { "203", new[] { "Think|He wants leaders who'll reverse the values. And he's afraid of what man could become, either way." } },
            // VI
            { "204", new[] { "Neutral|Science declaring its independence from philosophy. He doesn't blame it, but he doesn't think it knows what it's for." } },
            { "207", new[] { "Think|The objective man is a mirror. Very useful, very precious. But a mirror is not a goal." } },
            { "211", new[] { "Serious|Philosophical labourers sort what has been valued. Real philosophers command: 'thus it shall be.' Their knowing is creating." } },
            { "212", new[] { "Neutral|The philosopher is the bad conscience of his age. He has to be at odds with today." } },
            // VII
            { "214", new[] { "Smile|Our virtues. He promises we still have some. Just not the ones our grandfathers hung on the wall." } },
            { "225", new[] { "Serious|We want to abolish suffering. He wants to know what the discipline of great suffering made of us first." } },
            { "227", new[] { "Think|Honesty is the virtue we free spirits can't get rid of. So be honest to the end. Even with that." } },
            { "229", new[] { "Sad|Almost everything we call higher culture is cruelty turned inward and made spiritual. Tragedy, even. Even knowledge." } },
            { "230", new[] { "Think|Translate man back into nature. Homo natura. Stand before him the way he stands before the rest of nature, with nothing added." } },
            { "231", new[] { "Puzzled|He warns that what follows are only his own truths, fixed and stubborn deep down. Then he starts on women." } },
            { "232", new[] { "Serious|This is the part people quote against him. He's not ironic here, or not only. It's prejudice, written with the same sharpness as everything else." } },
            { "238", new[] { "Sad|He looks into everything else and sees masks. Here he sees nothing but the opinion of his century. I read it to the end anyway." } },
            { "239", new[] { "Neutral|He ends the women's section complaining that women are becoming emancipated. The world didn't listen to him. Good." } },
            // VIII
            { "240", new[] { "Smile|Wagner's Meistersinger overture, described like a landscape. He loved that music before he turned on it." } },
            { "241", new[] { "Smile|'We good Europeans.' He keeps calling himself that, against every nationalist of his day." } },
            { "242", new[] { "Think|The democratic movement makes Europeans alike and adaptable. He thinks that's exactly how tyrants of a new kind get made." } },
            { "244", new[] { "Smile|The Germans like what's cloudy and deep. He's German, and he's laughing at them." } },
            { "251", new[] { "Serious|He repeats ugly things that people said about Jews, and in the same breath he wants the anti-Semitic shouters thrown out of the country. Both are in it.", "Sad|His sister later handed his name to the anti-Semites he despised. Pages like this one are why it took some editing." } },
            { "256", new[] { "Think|Europe wants to become one, he says. Nationalism is just a sickness of the hour." } },
            // IX
            { "257", new[] { "Serious|Every elevation of the type 'man' was the work of an aristocratic society. The pathos of distance. Here it comes." } },
            { "259", new[] { "Serious|Life itself is appropriation and exploitation, he says. Not as a vice. As what living is. I don't want to agree. I can't quite refute it either." } },
            { "260", new[] { "Think|Master morality and slave morality. 'Good and bad' against 'good and evil.' That's where the title comes from." } },
            { "263", new[] { "Neutral|An instinct for rank. Being able to tell when something is above you, and keeping your hands off it." } },
            { "265", new[] { "Puzzled|Egoism belongs to the noble soul, he says. As a fact, not a fault. He keeps calling things facts." } },
            { "268", new[] { "Think|What makes people common is that they've had the same experiences, so they understand each other too quickly." } },
            { "270", new[] { "Sad|The deep sufferer is proud, and has to disguise himself. Cheerfulness can be a mask too." } },
            { "273", new[] { "Neutral|A man who strives after great things sees everyone around him as either a means or an obstacle. He says it, and doesn't flinch." } },
            { "278", new[] { "Smile|'Wanderer, who art thou?' 'Another mask! A second mask!' He's having fun." } },
            { "287", new[] { "Closed|'The noble soul has reverence for itself.' Not what it does. What it is." } },
            { "289", new string[0] },
            { "292", new[] { "Think|A philosopher is someone who keeps having strange experiences, sees, hears, suspects, hopes. And is often afraid of himself." } },
            { "294", new[] { "Smile|He ranks philosophers by the quality of their laughter. Even the gods laugh, he says. They can't help it, even at holy things." } },
            { "295", new[] { "Closed|The genius of the heart. Dionysus. He's been talking to a god this whole time, and only says so at the very end." } },
        };
    }
}
