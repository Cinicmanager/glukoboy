using System;
using System.Collections.Generic;

namespace Bubliklyuk
{
    // One bank per reading skill. Only authored distractors are presented.
    internal static class ReadingPractice
    {
        internal static readonly string[] Assemble = {
            "ми ну та", "бе рё за", "ко лё са", "ли мо над", "де ре во",
            "те ле фон", "бе ге мот", "са мо кат", "по ми дор", "ба ра бан",
            "ро бо ты", "ко тя та", "ре бя та", "по пу гай", "но со рог",
            "ли ся та", "ти ши на", "за бо та", "че мо дан", "ка ран даш"
        };

        // First word is the key. Its position on screen is shuffled independently.
        internal static readonly string[] Spelling = {
            "мыши мышы мыщи", "чашка чяшка чашко", "жираф жыраф жераф",
            "щука щюка щуко", "лыжи лыжы лышы", "чайка чяйка чайко",
            "чудо чюдо чюда", "роща рощя рощо", "шишка шышка шишко",
            "дружба друшба друшпа", "книга книго книгга", "трава трова траво",
            "вода вада водо", "река рика реко", "зима зимма зимо",
            "лиса лисса лисо", "окно акно акнно", "школа школо шкона",
            "мороз мароз марос", "заяц заец заиц"
        };

        internal static readonly string[] ChoiceKinds = { "story", "finish", "instruction", "silly" };
        internal static readonly List<ChoiceQuestion> Choices = CreateChoices();

        private static List<ChoiceQuestion> CreateChoices()
        {
            var cards = new List<ChoiceQuestion>();
            Story(cards, "У Сони мяч. У Миши мел. Что у Миши?", "мел мяч шар сок");
            Story(cards, "Кот спал на стуле. Пёс лёг на ковёр. Кто лёг на ковёр?", "пёс кот ёж лис");
            Story(cards, "Оля взяла грушу. Коля взял сливу. Кто взял грушу?", "Оля Коля Ира Миша");
            Story(cards, "Коля открыл окно. В дом влетела бабочка. Кто залетел в дом?", "бабочка муха птица оса");
            Story(cards, "Папа сварил суп. Дима нарезал хлеб. Что нарезал Дима?", "хлеб сыр лук торт");
            Story(cards, "Мила мыла чашку. Витя мыл ложку. Что мыла Мила?", "чашку ложку вилку миску");
            Story(cards, "Лена нашла гриб. Олег нашёл шишку. Кто нашёл гриб?", "Лена Олег Вера Женя");
            Story(cards, "Ночью шёл снег. Утром вышло солнце. Когда шёл снег?", "ночью утром днём вечером");
            Story(cards, "Рома взял санки. Лиза взяла лыжи. Что взял Рома?", "санки лыжи коньки ролики");
            Story(cards, "Утка нырнула в пруд. Гусь остался на траве. Кто нырнул?", "утка гусь лебедь аист");
            Story(cards, "В саду рос дуб. У дома росла липа. Что росло у дома?", "липа дуб ель клён");
            Story(cards, "На ветке сидели грач и сова. Грач улетел. Кто остался?", "сова грач дрозд воробей");
            Story(cards, "Папа купил сок. Мама купила чай. Кто купил чай?", "мама папа брат дед");
            Story(cards, "Ира рисовала море. Над ним она нарисовала луну. Что было над морем?", "луна туча звезда утка");
            Story(cards, "Лёва строил дом из песка. Волна смыла дом. Что его смыло?", "волна туча буря река");
            Story(cards, "У Маши бант. Он красный. Какого цвета бант?", "красный синий белый жёлтый");
            Story(cards, "Во дворе лаял пёс. В доме мяукал кот. Кто был в доме?", "кот пёс ёж хомяк");
            Story(cards, "Сначала Аня пела. Потом она танцевала. Что Аня делала сначала?", "пела спала читала танцевала");
            Story(cards, "Начался дождь. Саша раскрыл зонт. Что раскрыл Саша?", "зонт рюкзак книгу дверь");
            Story(cards, "Таня лепила зайца. Егор лепил слона. Кого лепил Егор?", "слона зайца кота тигра");

            Finish(cards, "Мёд делают …", "пчёлы волки гуси куры");
            Finish(cards, "В тетради пишут …", "ручкой ложкой вилкой шапкой");
            Finish(cards, "Зимой с неба падают белые …", "снежинки лепестки тарелки носки");
            Finish(cards, "Птенцов в гнезде кормит …", "птица рыба мышь коза");
            Finish(cards, "У слона длинный …", "хобот клюв рог плавник");
            Finish(cards, "Для супа мне нужна …", "ложка шапка книга кисть");
            Finish(cards, "На каток берут …", "коньки ласты лыжи кеды");
            Finish(cards, "В будке лает …", "пёс кот бык слон");
            Finish(cards, "На грядке выросла …", "морковь луна чашка куртка");
            Finish(cards, "Весной на ветках распустились …", "листья тучи носки камни");
            Finish(cards, "Ключом открывают …", "замок ветер небо море");
            Finish(cards, "По рельсам едет …", "поезд самокат трактор автобус");
            Finish(cards, "Зимой для тепла на шею повяжи …", "шарф шкаф стол снег");
            Finish(cards, "Зубы чистят …", "щёткой ложкой книгой шишкой");
            Finish(cards, "У ёжика на спине растут …", "иголки перья листья ветки");
            Finish(cards, "После дождя на небе сияет …", "радуга чашка лужа ваза");
            Finish(cards, "В вазу с водой поставили …", "цветы стулья дома машины");
            Finish(cards, "Дрова рубят …", "топором мячом хлебом мелом");
            Finish(cards, "Морковь любит грызть …", "заяц окунь кит муха");
            Finish(cards, "Чтобы видеть в темноте, включи …", "фонарь чайник душ радио");

            Instruction(cards, "Нажми на слово «кот».", "кот кит рот пот");
            Instruction(cards, "Найди слово «мак».", "мак рак бак лак");
            Instruction(cards, "Выбери слово «шар».", "шар пар жар дар");
            Instruction(cards, "Нажми на слово «лук».", "лук лак жук луг");
            Instruction(cards, "Найди слово «коса».", "коса коза роса оса");
            Instruction(cards, "Покажи слово «дом».", "дом дым том сом");
            Instruction(cards, "Найди слово «миска».", "миска мишка мышка маска");
            Instruction(cards, "Выбери слово «молоко».", "молоко молоток облако яблоко");
            Instruction(cards, "Нажми на слово «ветка».", "ветка сетка метка детка");
            Instruction(cards, "Покажи слово «сон».", "сон слон сок нос");
            Instruction(cards, "Выбери слово, которое начинается с буквы М.", "мост куст пост лист");
            Instruction(cards, "Покажи слово, которое кончается на букву Т.", "кит сыр мяч дом");
            Instruction(cards, "Нажми на слово, которое начинается со слога РА.", "рама гора кора нора");
            Instruction(cards, "Найди слово, которое кончается на слог НА.", "луна нога нора утро");
            Instruction(cards, "Нажми на название птицы.", "сова лиса коза муха");
            Instruction(cards, "Выбери название цветка.", "роза каша рыба ваза");
            Instruction(cards, "Найди то, что можно пить.", "вода мыло мяч сыр");
            Instruction(cards, "Нажми на название цвета.", "синий слива сани сила");
            Instruction(cards, "Покажи название фрукта.", "груша крыша мышка кошка");
            Instruction(cards, "Прочитай слова и выбери имя мальчика.", "Петя Маша Лена Оля");

            // The first phrase in each row is deliberately impossible.
            Silly(cards, "Камень поёт", "Птица поёт", "Кот спит", "Рыба плывёт");
            Silly(cards, "Стул растёт", "Дуб растёт", "Мяч летит", "Пёс бежит");
            Silly(cards, "Шарф лает", "Пёс лает", "Кот мурчит", "Жук ползёт");
            Silly(cards, "Стол читает", "Папа читает", "Сын рисует", "Мама поёт");
            Silly(cards, "Снег кипит", "Снег тает", "Вода кипит", "Лёд тает");
            Silly(cards, "Дом мяукает", "Кот мяукает", "Гусь шипит", "Бык мычит");
            Silly(cards, "Чай смеётся", "Даня бежит", "Маша спит", "Рома поёт");
            Silly(cards, "Сыр читает", "Сыр тает", "Ира читает", "Папа пишет");
            Silly(cards, "Каша читает", "Оса летает", "Ветер дует", "Дождь идёт");
            Silly(cards, "Луна лает", "Луна светит", "Солнце греет", "Снег идёт");
            Silly(cards, "Суп рисует", "Суп кипит", "Дед рисует", "Малыш спит");
            Silly(cards, "Шкаф чихает", "Кот чихает", "Кит плывёт", "Утка плывёт");
            Silly(cards, "Чашка жуёт", "Конь жуёт", "Коза ест", "Лось идёт");
            Silly(cards, "Зонт мурчит", "Кот мурчит", "Ёж фыркает", "Пёс рычит");
            Silly(cards, "Окно бежит", "Конь бежит", "Утка ныряет", "Заяц скачет");
            Silly(cards, "Мел храпит", "Пёс храпит", "Сова летит", "Крот роет");
            Silly(cards, "Вилка мычит", "Хор поёт", "Врач лечит", "Повар варит");
            Silly(cards, "Хлеб пишет", "Оля пишет", "Дима читает", "Галя шьёт");
            Silly(cards, "Носок рычит", "Тигр рычит", "Лев лежит", "Слон идёт");
            Silly(cards, "Бант храпит", "Вода течёт", "Лист упал", "Гром гремит");
            return cards;
        }

        private static void Story(List<ChoiceQuestion> cards, string prompt, string options)
        {
            Add(cards, "story", prompt, options, "Прочитай ещё раз. Найди в тексте ответ на вопрос.");
        }

        private static void Finish(List<ChoiceQuestion> cards, string prompt, string options)
        {
            Add(cards, "finish", prompt, options, "Прочитай фразу с каждым словом. Что подходит по смыслу?");
        }

        private static void Instruction(List<ChoiceQuestion> cards, string prompt, string options)
        {
            Add(cards, "instruction", prompt, options, "Прочитай, что нужно найти. Проверь каждую букву.");
        }

        private static void Silly(List<ChoiceQuestion> cards, params string[] phrases)
        {
            string options = String.Join(" ", Array.ConvertAll(phrases, phrase => phrase.Replace(' ', '\u00a0')));
            Add(cards, "silly", "Найди нелепицу. Чего не бывает?", options, "Подумай, кто может так делать.");
        }

        private static void Add(List<ChoiceQuestion> cards, string kind, string prompt, string options, string hint)
        {
            cards.Add(new ChoiceQuestion(kind + cards.Count, kind, prompt, options.Split(' ')[0], options, hint));
        }
    }

    // Shuffle each skill separately. At refill, keep recently seen cards away
    // from the front so a replacement cannot show the same prompt and options.
    internal sealed class ReadingDeck
    {
        private readonly Random random;
        private readonly Dictionary<string, List<ChoiceQuestion>> pools =
            new Dictionary<string, List<ChoiceQuestion>>();
        private readonly Dictionary<string, Queue<int>> decks = new Dictionary<string, Queue<int>>();
        private readonly Dictionary<string, Queue<int>> recent = new Dictionary<string, Queue<int>>();

        internal ReadingDeck(Random random)
        {
            this.random = random;
            foreach (string kind in ReadingPractice.ChoiceKinds)
                pools.Add(kind, ReadingPractice.Choices.FindAll(card => card.Kind == kind));
        }

        private int Draw(string kind, int size)
        {
            if (!decks.ContainsKey(kind))
            {
                decks.Add(kind, new Queue<int>());
                recent.Add(kind, new Queue<int>());
            }
            Queue<int> deck = decks[kind], tail = recent[kind];
            if (deck.Count == 0)
            {
                List<int> order = new List<int>();
                for (int i = 0; i < size; i++) order.Add(i);
                for (int i = size - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    int temp = order[i]; order[i] = order[j]; order[j] = temp;
                }
                foreach (int i in order) if (!tail.Contains(i)) deck.Enqueue(i);
                foreach (int i in order) if (tail.Contains(i)) deck.Enqueue(i);
            }
            int next = deck.Dequeue();
            tail.Enqueue(next);
            if (tail.Count > 4) tail.Dequeue();
            return next;
        }

        internal string Assembly()
        {
            return ReadingPractice.Assemble[Draw("assemble", ReadingPractice.Assemble.Length)];
        }

        internal string Spelling()
        {
            return ReadingPractice.Spelling[Draw("spelling", ReadingPractice.Spelling.Length)];
        }

        internal ChoiceQuestion Choice(string kind)
        {
            if (kind == null) kind = ReadingPractice.ChoiceKinds[random.Next(ReadingPractice.ChoiceKinds.Length)];
            List<ChoiceQuestion> cards = pools[kind];
            return cards[Draw(kind, cards.Count)];
        }
    }
}
