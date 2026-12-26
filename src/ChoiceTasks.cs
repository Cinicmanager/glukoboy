using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace Bubliklyuk
{
    internal sealed class ChoiceQuestion
    {
        internal readonly string Id, Kind, Prompt, Correct, Hint;
        internal readonly string[] Options, Sequence;
        internal ChoiceQuestion(string id, string kind, string prompt, string correct,
            string options, string hint, string sequence = null)
        {
            Id = id; Kind = kind; Prompt = prompt; Correct = correct; Hint = hint;
            Options = options.Split(' ');
            Sequence = sequence == null ? new string[0] : sequence.Split(' ');
        }
    }

    // Exactly 60 authored cards. Pictures are embedded resources, not network downloads.
    internal static class ChoiceBank
    {
        internal static readonly List<ChoiceQuestion> All = Create();
        private static List<ChoiceQuestion> Create()
        {
            List<ChoiceQuestion> cards = new List<ChoiceQuestion>();
            // Each row has three matches for its explicit rule, then one exception.
            // Different rules and matching trios keep the same pictures useful.
            string[] food = {
                "syr luk sup slon", "tort sok syr pes",
                "luk sok tort sova", "sup tort sok pila" };
            foreach (string row in food) AddOdd(cards, "Что лишнее среди еды и напитков?", row, "Три картинки показывают то, что едят или пьют.");
            string[] animals = {
                "kot kit koza dom", "pes ryba slon sok",
                "lisa sova rak pila", "ezh osa utka syr" };
            foreach (string row in animals) AddOdd(cards, "Что лишнее среди животных?", row, "К животным относятся и звери, и птицы, и рыбы, и насекомые.");
            AddOdd(cards, "У троих есть крылья. Кто лишний?", "sova osa zhuk koza", "У птиц и многих насекомых есть крылья.");
            AddOdd(cards, "У троих есть крылья. Кто лишний?", "utka osa zhuk pes", "У жука крылья спрятаны под твёрдыми надкрыльями.");
            AddOdd(cards, "У троих есть крылья. Кто лишний?", "sova utka zhuk kit", "У морского зверя нет крыльев.");
            AddOdd(cards, "У троих по четыре ноги. Кто лишний?", "kot lisa slon utka", "Сосчитай ноги у зверей и у птицы.");
            AddOdd(cards, "У троих по четыре ноги. Кто лишний?", "pes koza slon zhuk", "У жука шесть ног, а у этих зверей — четыре.");
            AddOdd(cards, "У троих по четыре ноги. Кто лишний?", "kot koza lisa osa", "Насекомое отличается числом ног.");
            AddOdd(cards, "Кому вода не служит домом?", "kit ryba rak slon", "Три животных живут в воде. Четвёртое — на суше.");
            AddOdd(cards, "Кому вода не служит домом?", "kit ryba rak koza", "Уметь пить воду — не то же самое, что жить в ней.");
            AddOdd(cards, "Кому вода не служит домом?", "kit ryba rak ezh", "Этот зверёк прячется на земле среди травы и листьев.");
            AddOdd(cards, "Что появилось в природе, а не сделано людьми?", "vaza pila shar roza", "Три вещи сделали люди. Растение выросло само.");
            AddOdd(cards, "Что появилось в природе, а не сделано людьми?", "miska kukla zont ryba", "Посуда, игрушка и зонт сделаны человеком.");
            AddOdd(cards, "Что появилось в природе, а не сделано людьми?", "dom lodka tort slon", "Дом строят, лодку мастерят, торт готовят.");
            AddOdd(cards, "Что само не растёт?", "roza grib koza vaza", "Растение, гриб и животное могут расти.");
            AddOdd(cards, "Что само не растёт?", "luk kot utka lodka", "Живые существа растут, а транспорт делают люди.");
            AddOdd(cards, "Что само не растёт?", "slon osa ezh zont", "Животные вырастают из детёнышей. Вещи сами не растут.");
            AddOdd(cards, "У троих есть шерсть. У кого её нет?", "pes koza lisa rak", "У рака твёрдый панцирь вместо шерсти.");
            AddOdd(cards, "У троих есть шерсть. У кого её нет?", "kot pes lisa sova", "У птицы перья, а у этих зверей шерсть.");
            AddOdd(cards, "У троих есть шерсть. У кого её нет?", "kot koza pes osa", "Насекомое не покрыто шерстью, как эти звери.");
            AddOdd(cards, "Что лишнее среди растений и грибов?", "roza luk grib myach", "Здесь подходят и растения, и грибы. Игрушка не подходит.");
            AddOdd(cards, "Что лишнее среди еды, питья и посуды?", "miska sok luk kukla", "Посуда нужна для еды и питья. Найди игрушку.");
            AddOdd(cards, "Что лишнее среди еды, питья и посуды?", "miska tort syr shar", "Три картинки связаны с едой. А одна — с игрой.");
            AddOdd(cards, "У троих есть лапы. У кого их нет?", "kot pes lisa ryba", "У рыбы плавники, а не лапы.");
            AddDescription(cards, "У кого есть рога и копыта?", "koza", "koza kot pes utka", "Этот зверь любит траву и говорит: ме-е.");
            AddDescription(cards, "Кто рыжий и с пушистым хвостом?", "lisa", "lisa slon koza rak", "Это лесная героиня сказок.");
            AddDescription(cards, "Кто живёт в море и дышит воздухом?", "kit", "kit ryba rak zhuk", "Этот большой морской зверь всплывает, чтобы вдохнуть.");
            AddDescription(cards, "Кто жужжит и имеет шесть ног?", "zhuk", "zhuk ryba sova ezh", "Ищи насекомое с твёрдой спинкой.");
            AddDescription(cards, "Кто летает и может ужалить?", "osa", "osa sova kit lisa", "У этого насекомого полосатое брюшко.");
            AddDescription(cards, "У какого цветка есть шипы на стебле?", "roza", "roza grib luk dom", "Этот цветок часто дарят в букете.");
            AddDescription(cards, "Что светит на ночном небе?", "luna", "luna vaza syr roza", "Иногда она круглая, иногда похожа на серп.");
            AddDescription(cards, "У чего есть крыша, окна и дверь?", "dom", "dom lodka miska grib", "В нём живут люди.");
            AddDescription(cards, "Какую игрушку укладывают в кроватку?", "kukla", "kukla pila luk ryba", "Эта игрушка похожа на человека.");
            AddDescription(cards, "Из чего кот пьёт воду?", "miska", "miska zont shar syr", "Ищи посуду с низкими краями.");
            AddDescription(cards, "Какой овощ щиплет глаза, когда его режут?", "luk", "luk grib roza tort", "Его очищают от шелухи и добавляют в суп.");
            AddDescription(cards, "Что растёт в лесу и имеет шляпку?", "grib", "grib roza vaza dom", "У него есть ножка, но он не ходит.");
            AddDescription(cards, "Что украшают свечами в день рождения?", "tort", "tort sok luk syr", "Это сладкое угощение режут на кусочки.");
            AddDescription(cards, "Кто сворачивается в колючий клубок?", "ezh", "ezh kit pes koza", "Так этот маленький зверёк защищается.");
            AddDescription(cards, "Кто умеет плавать и носит перья?", "utka", "utka ryba rak lisa", "Ищи водоплавающую птицу.");
            AddPattern(cards, "square circle square circle ?", "square", "square circle triangle star");
            AddPattern(cards, "circle triangle circle triangle ?", "circle", "circle triangle square star");
            AddPattern(cards, "triangle star triangle star ?", "triangle", "triangle star square circle");
            AddPattern(cards, "square star square star ?", "square", "square star triangle circle");
            AddPattern(cards, "star star circle star star ?", "circle", "circle star square triangle");
            AddPattern(cards, "square square triangle square square ?", "triangle", "triangle square circle star");
            AddPattern(cards, "triangle square circle triangle square ?", "circle", "circle triangle square star");
            AddPattern(cards, "circle star triangle circle star ?", "triangle", "triangle circle star square");
            AddPattern(cards, "1 2 3 ?", "4", "4 2 5 6");
            AddPattern(cards, "3 4 5 ?", "6", "6 4 7 8");
            AddPattern(cards, "4 5 6 ?", "7", "7 5 8 9");
            AddPattern(cards, "6 7 8 ?", "9", "9 6 7 10");
            AddPattern(cards, "4 3 2 ?", "1", "1 0 3 5");
            AddPattern(cards, "6 5 4 ?", "3", "3 2 5 7");
            AddPattern(cards, "9 8 7 ?", "6", "6 5 8 10");
            return cards;
        }
        private static void AddOdd(List<ChoiceQuestion> cards, string prompt, string options, string hint)
        {
            string[] tokens = options.Split(' ');
            cards.Add(new ChoiceQuestion("odd" + cards.Count, "odd", prompt, tokens[3], options, hint));
        }
        private static void AddDescription(List<ChoiceQuestion> cards, string prompt, string answer, string options, string hint)
        {
            cards.Add(new ChoiceQuestion("describe" + cards.Count, "describe", prompt, answer, options, hint));
        }
        private static void AddPattern(List<ChoiceQuestion> cards, string sequence, string answer, string options)
        {
            cards.Add(new ChoiceQuestion("pattern" + cards.Count, "pattern", "Что дальше?", answer, options,
                Char.IsDigit(answer[0]) ? "Посмотри, как меняется число: на один больше или меньше." :
                "Найди кусочек ряда, который повторяется.", sequence));
        }
    }

    internal sealed class ChoiceDeck
    {
        private readonly Random random;
        private readonly Dictionary<string, Queue<ChoiceQuestion>> decks = new Dictionary<string, Queue<ChoiceQuestion>>();
        private readonly Queue<string> recent = new Queue<string>();
        private int turn;
        internal ChoiceDeck(Random random) { this.random = random; }
        internal ChoiceQuestion Next(string kind)
        {
            if (kind == null) kind = new string[] { "odd", "describe", "odd", "pattern" }[turn++ % 4];
            Queue<ChoiceQuestion> deck;
            if (!decks.TryGetValue(kind, out deck) || deck.Count == 0)
            {
                List<ChoiceQuestion> pool = ChoiceBank.All.FindAll(delegate(ChoiceQuestion c) { return c.Kind == kind; });
                for (int i = pool.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1); ChoiceQuestion temp = pool[i]; pool[i] = pool[j]; pool[j] = temp;
                }
                List<ChoiceQuestion> ordered = pool.FindAll(delegate(ChoiceQuestion c) { return !recent.Contains(c.Id); });
                // Reintroduce recent cards oldest first, so a reshuffle cannot
                // immediately repeat a card at a deck boundary.
                foreach (string oldId in recent)
                    ordered.AddRange(pool.FindAll(delegate(ChoiceQuestion c) { return c.Id == oldId; }));
                deck = new Queue<ChoiceQuestion>(ordered); decks[kind] = deck;
            }
            ChoiceQuestion card = deck.Dequeue();
            recent.Enqueue(card.Id); while (recent.Count > 12) recent.Dequeue();
            return card;
        }
    }

    internal enum ChoiceResult { Ignored, Wrong, Replace, Correct }
    internal sealed class ChoiceRound
    {
        internal readonly ChoiceQuestion Question;
        internal readonly string[] Options;
        internal readonly int CorrectIndex;
        internal int Errors { get; private set; }
        private long availableAt;
        private bool finished;
        internal ChoiceRound(ChoiceQuestion question, Random random, int previousIndex, long now)
        {
            Question = question;
            List<string> wrong = new List<string>(question.Options);
            wrong.Remove(question.Correct);
            for (int i = wrong.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1); string temp = wrong[i]; wrong[i] = wrong[j]; wrong[j] = temp;
            }
            // On replacement the correct position always changes, not just probably.
            CorrectIndex = previousIndex >= 0 ? (previousIndex + 1 + random.Next(3)) % 4 : random.Next(4);
            Options = new string[4];
            int at = 0;
            for (int i = 0; i < 4; i++) Options[i] = i == CorrectIndex ? question.Correct : wrong[at++];
            availableAt = now + 3000;
        }
        internal long Remaining(long now) { return Math.Max(0, availableAt - now); }
        internal ChoiceResult Answer(int index, long now)
        {
            if (finished || index < 0 || index >= 4 || now < availableAt) return ChoiceResult.Ignored;
            availableAt = now + 800;
            if (index == CorrectIndex) { Errors = 0; finished = true; return ChoiceResult.Correct; }
            Errors++;
            if (Errors >= 2) { finished = true; return ChoiceResult.Replace; }
            return ChoiceResult.Wrong;
        }
    }

    internal static class ChoiceArt
    {
        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string> {
            {"kot","кот"},{"pes","пёс"},{"myach","мяч"},{"sok","сок"},{"dom","дом"},
            {"ezh","ёж"},{"zhuk","жук"},{"kit","кит"},{"syr","сыр"},{"luk","лук"},
            {"osa","оса"},{"rak","рак"},{"lisa","лиса"},{"sova","сова"},{"utka","утка"},
            {"ryba","рыба"},{"grib","гриб"},{"roza","роза"},{"luna","луна"},{"shar","шар"},
            {"sup","суп"},{"tort","торт"},{"zont","зонт"},{"slon","слон"},{"koza","коза"},
            {"kukla","кукла"},{"miska","миска"},{"vaza","ваза"},{"pila","пила"},{"lodka","лодка"},
            {"circle","круг"},{"square","квадрат"},{"triangle","треугольник"},{"star","звезда"}
        };
        internal static string Label(string token) { string text; return Labels.TryGetValue(token, out text) ? text : token; }
        internal static bool IsPicture(string token) { return Labels.ContainsKey(token) && token != "circle" && token != "square" && token != "triangle" && token != "star"; }
        internal static void DrawSymbol(Graphics g, string token, RectangleF box)
        {
            float side = Math.Min(box.Width, box.Height) * .72f;
            RectangleF r = new RectangleF(box.X + (box.Width - side) / 2, box.Y + (box.Height - side) / 2, side, side);
            // Shapes share a colour; the rule can be read without colour perception.
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(109, 69, 185)))
            {
                if (token == "circle") g.FillEllipse(brush, r);
                else if (token == "square") g.FillRectangle(brush, r);
                else if (token == "triangle") g.FillPolygon(brush, new PointF[] {
                    new PointF(r.X + r.Width / 2,r.Top), new PointF(r.Right,r.Bottom), new PointF(r.Left,r.Bottom) });
                else if (token == "star")
                {
                    PointF[] points = new PointF[10];
                    for (int i = 0; i < 10; i++)
                    {
                        double a = i * Math.PI / 5 - Math.PI / 2;
                        float radius = side * (i % 2 == 0 ? .5f : .22f);
                        points[i] = new PointF(r.X + side / 2 + radius * (float)Math.Cos(a), r.Y + side / 2 + radius * (float)Math.Sin(a));
                    }
                    g.FillPolygon(brush, points);
                }
                else
                {
                    using (Font font = new Font("Segoe UI", Math.Max(16, side * .7f), FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(token, font, brush, box, format);
                }
            }
        }
    }
}
