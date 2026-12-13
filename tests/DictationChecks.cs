using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Bubliklyuk
{
    internal static class DictationChecks
    {
        private static readonly string[] Expected = {
            "сапоги", "собака", "корова", "ворона", "сорока",
            "малина", "бананы", "лимоны", "молоко", "кубики",
            "лопата", "панама", "ракета", "монета", "бумага",
            "вагоны", "ворота", "колено", "полено", "погода",
            "солома", "лопухи", "машина", "рыбаки", "петухи",
            "синица", "пироги", "пижама", "радуга", "голова",
            "волосы", "болото", "посуда", "кабина", "заборы",
            "золото", "пилоты", "дорога", "газета", "кулаки"
        };
        // SHA-256 values from tools/audio/dictation-manifest.json. These also
        // detect swapped recordings even when their duration and pauses look valid.
        private static readonly string[] AudioHashes = {
            "1c27a01a4dbf0b2f32789ee09a219d320cb7219e7ecd2ab15ef92c8a23c1183f",
            "ff3d33044dbd72725f823d004f00171b55fa651f42e180ec393fe67e96d5f3ef",
            "2fa2675807c275163439148a21babd45bf534f693c7b46bda1685467f73d1a44",
            "e11af9bafea5a28705adaa040775af43cee1315f126ed21e371e7d455e60f256",
            "4d2992798ea74ca07502a358669082cc08f60a0e0838c714877fa26199f8000e",
            "6b88961485e5526f35e7da4603b69d3af4760fbb80e10bc9da03c0f795334704",
            "a6e8c60e6d11d89e7b4103154dad418556107d8f144d4654a808bfd27d66f8e0",
            "d88d4b1248dc1d4eef78acfd8485bd3a110c3e2a13d61ee854412f5010ff2ecb",
            "169bed46f59b08fec7247c054d039dd8694ceecc10883603e1ea2c90fbe1419c",
            "10550f7b8d71a64ef6c65b015a821e97887bfed1b33ab460f11a4512aa3a21ba",
            "b39a0cc7bdecfd51fb34ae0a72e4443a5ccb44d9e1b1cd0502fe13a7042b0334",
            "cec0ce8422ebf1c5511315b4b9428bea5a73b27e710e8839e15208341df55283",
            "ca8a83e9caef1658f3702b62fd87bd4687d0698854b13cd902f1bae5ef72ac01",
            "7fe3b466c03ffc150dbf45fde0254980573afb0bf565ca24a07653102b734016",
            "438b882725b19deabf242db909220269e32576d9e2ba2b46f7f2625497c14057",
            "7d162edb07c40137a613e8dd5a9d4fbc13394a3c1d5f4ae77d917ea51f0f8f4c",
            "70e75ec04b51f7c10a7f0e6a829d09b521f6d5cd8aa83cbf6a37b282bc20eaf2",
            "d64440ade75ca414d25e2070a9d2e413c62f80c5d15d6d2597315d9c7f72738e",
            "06b16fcd3470b1839826dde06d760d7572f935c07201f43fa2d70cd56d2e0e0f",
            "32b7a3a17a98706c45593139240a23ae68a63d5a1a3f3b672fda2718079f7063",
            "0435d7cc59118b1ff207fbb8c93a16ced1d8c247e083884edbe635eaa313314a",
            "70efec0882e4ef18ce42c8a1beef491a8115518a3b75480234e437e06e40ef57",
            "e10a790e61d21d1d0d435223e2200748723480e7a356c817fb646d57a9228cd4",
            "7705af355983374b24aedb015027430cdbcafa4106a35df04705f2afcd07a6c5",
            "2f0b105d76e500e8670b3ad2d906988fd30674b412e679031282dc74fbe97ed9",
            "fd059aa15d12db7b75f73e149f9380f611a044365ef5dab9e533c5b84e93e296",
            "f7c64bbdcd09834a1e1539874b3dfdca09c5975ed234969e2c5d668e8a425d71",
            "cc510aed162fe2549bda48cf0d87dd4d3d6da3cebd0c659d353e381905b23305",
            "7fcd0bb6009838008fafc826b88e1a12a441c9a1e53b6f149a3df149573e70e5",
            "38e144803c5f4b5e968feb7e083fba123bb613023272759897220eeb8b7ebfd5",
            "3ff5331ecfe2dbb060749bbc93671447569a5c1748556990d68ff02f14667d41",
            "2d86fe0ce359507dbcf9f8a788a8da7714a04bbbc70701dc40a82d26ca98be56",
            "85724c574090fb2608450186b19013eae230c1057700423a8f88da16e19559e6",
            "9de7af7b25ff5d8ed8d211f2efe4f8a1c4376d1c7c398ab48b3ddae1e87d76a5",
            "fe2b6e9342a909e69560b1add78746f96278dec9f84fe073a32c03607e7028b2",
            "d06b0b0b6c056e1f1202279cd629782661dc1cfb48051a89c6b791c622d34447",
            "5f1dceba24ab830a5dea32bd470622d1aab111602c54af003de708a29045f863",
            "d98e1b775661af2290f82d3e2a27e41f0524dc2a86628b183ff4028b161dc108",
            "d8d5032e7d05cc194fb48fc7107a8ff526ee23762911d21d1eed4551a0732dbc",
            "d3600a5f8d1c6d1e56da652110810b72c4f1af805c93fe177e47953e814ed774"
        };

        internal static void Run(Action<bool, string> check)
        {
            ContentAndAnswers(check);
            Audio(check);
            DeckCycles(check);
            CurrentMix(check);
        }

        private static void ContentAndAnswers(Action<bool, string> check)
        {
            check(Expected.Length == 40 && DictationBank.All.Count == Expected.Length, "Forty three-syllable dictations remain active");
            HashSet<string> texts = new HashSet<string>(), keys = new HashSet<string>();
            for (int i = 0; i < Expected.Length; i++)
            {
                DictationCard card = DictationBank.All[i];
                string id = (i + 21).ToString("00", CultureInfo.InvariantCulture);
                check(card.Id == id && card.Text == Expected[i] && texts.Add(card.Text), "Manifest text and ID " + id);
                check(card.Resource == "dictation-" + id + ".wav", "Matching recording name " + id);
                check(Regex.IsMatch(card.Text, @"^[а-яё]{6}$"),
                    "Only six-letter active words");
                check(Regex.Matches(card.Text, "[аеёиоуыэюя]").Count == 3,
                    "Three vowel nuclei per active dictation");
                check(card.SpokenSyllables.Count == 3, "Every active word uses separate spoken syllables");
                for (int syllable = 0; syllable < card.SpokenSyllables.Count; syllable++)
                    check(card.SpokenSyllables[syllable] == card.Text.Substring(syllable * 2, 2) &&
                        Regex.IsMatch(card.SpokenSyllables[syllable], @"^[бвгджзйклмнпрстфхцчшщ][аеёиоуыэюя]$"),
                        "Three easy open syllables exactly spell the word");
                Exercise exercise = card.ToExercise();
                check(exercise.Kind == "dictation" && !exercise.Numeric && exercise.Choice == null &&
                    exercise.DictationResource == card.Resource && keys.Add(exercise.Key), "Distinct typed dictation exercise");
                check(exercise.Text.IndexOf(card.Text, StringComparison.OrdinalIgnoreCase) < 0 &&
                    exercise.Instruction.IndexOf(card.Text, StringComparison.OrdinalIgnoreCase) < 0 &&
                    exercise.Question.Length == 0 && exercise.Picture == null, "No visible answer or answer picture");
                check(exercise.Matches(card.Text) && exercise.Matches(card.Text.ToLowerInvariant()) &&
                    exercise.Matches("  " + card.Text.ToUpperInvariant() + " .  "),
                    "Case, spaces and optional final period accepted");
                foreach (string wrong in new string[] { "", card.Text.Substring(0, 2), card.Text.Substring(2),
                    card.Text + " суп", card.Text + "..", card.Text + "!", card.Text.Insert(2, " "),
                    card.Text + card.Text, card.Text.Substring(0, card.Text.Length - 1),
                    Expected[(i + 1) % Expected.Length] })
                    check(!exercise.Matches(wrong), "Incomplete, changed or punctuated word rejected");
                check(exercise.Matches(card.Text), "Errors do not change the expected dictation");
            }
            check(DictationBank.Matches("ёлка", " ЕЛКА. "), "Dictation keeps existing е/ё equivalence");
            check(!DictationBank.Matches(Expected[0], null) &&
                !DictationBank.Matches(Expected[0], new string(' ', DictationBank.MaxAnswerLength) + Expected[0]),
                "Empty and excessive dictation input rejected");
            check(AnswerRules.Matches("ёж", false, " ЕЖ ") && !AnswerRules.Matches("ёж", false, "ёж."),
                "Ordinary text answer rules remain unchanged");
            check(AnswerRules.Matches("6", true, "06") && !AnswerRules.Matches("6", true, "6.") &&
                !AnswerRules.Matches("6", true, "-6"), "Numeric answer rules remain unchanged");
        }

        private static byte[] Resource(string name, Action<bool, string> check)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                check(stream != null, "Embedded audio exists: " + name);
                using (MemoryStream bytes = new MemoryStream()) { stream.CopyTo(bytes); return bytes.ToArray(); }
            }
        }
        private static short[] PcmSamples(byte[] wav, Action<bool, string> check)
        {
            check(wav.Length >= 44 && Encoding.ASCII.GetString(wav, 0, 4) == "RIFF" &&
                Encoding.ASCII.GetString(wav, 8, 4) == "WAVE", "Valid WAV container");
            check(BitConverter.ToInt32(wav, 4) + 8 == wav.Length, "WAV length is intact");
            bool format = false;
            short[] samples = null;
            for (int offset = 12; offset + 8 <= wav.Length; )
            {
                string chunk = Encoding.ASCII.GetString(wav, offset, 4);
                int length = BitConverter.ToInt32(wav, offset + 4), data = offset + 8;
                check(length >= 0 && length <= wav.Length - data, "WAV chunk within resource");
                if (chunk == "fmt ")
                {
                    check(length >= 16 && BitConverter.ToInt16(wav, data) == 1 &&
                        BitConverter.ToInt16(wav, data + 2) == 1 && BitConverter.ToInt32(wav, data + 4) == 22050 &&
                        BitConverter.ToInt32(wav, data + 8) == 44100 && BitConverter.ToInt16(wav, data + 12) == 2 &&
                        BitConverter.ToInt16(wav, data + 14) == 16, "Uncompressed mono 22050 Hz 16-bit audio");
                    format = true;
                }
                if (chunk == "data")
                {
                    check(length > 0 && length % 2 == 0, "Nonempty complete audio samples");
                    samples = new short[length / 2];
                    Buffer.BlockCopy(wav, data, samples, 0, length);
                }
                offset = data + length + length % 2;
            }
            check(format && samples != null, "WAV has format and samples");
            return samples;
        }
        private static void Audio(Action<bool, string> check)
        {
            string[] resourceNames = Assembly.GetExecutingAssembly().GetManifestResourceNames();
            for (int retired = 1; retired <= 20; retired++)
                check(Array.IndexOf(resourceNames, "dictation-" + retired.ToString("00", CultureInfo.InvariantCulture) + ".wav") < 0,
                    "Retired two-syllable recordings are not embedded in the game");
            check(Array.IndexOf(resourceNames, "dictation-intro.wav") < 0, "Retired introduction is absent");
            check(DictationBank.IntroResources.Count == 5, "Five introduction variants");
            HashSet<string> introductions = new HashSet<string>();
            foreach (string name in DictationBank.IntroResources)
            {
                byte[] introWav = Resource(name, check);
                short[] intro = PcmSamples(introWav, check);
                check(Array.Exists(intro, delegate(short value) { return value != 0; }),
                    "Introduction contains non-silent audio: " + name);
                using (SHA256 sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(introWav)).Replace("-", "").ToLowerInvariant();
                    check(hash != "fead5d659e35d24c69cddb89aed239074693b0e396c8f0ea33621a2138e0b34c" &&
                        introductions.Add(hash), "Distinct new introduction: " + name);
                }
            }
            check(AudioHashes.Length == Expected.Length, "One audio hash per word");
            for (int i = 0; i < Expected.Length; i++)
            {
                byte[] wav = Resource(DictationBank.All[i].Resource, check);
                using (SHA256 sha = SHA256.Create())
                    check(BitConverter.ToString(sha.ComputeHash(wav)).Replace("-", "").ToLowerInvariant() == AudioHashes[i],
                        "Audio exactly matches the three-syllable manifest: " + DictationBank.All[i].Id);
                short[] samples = PcmSamples(wav, check);
                check(samples.Length > 110250, "Each loop contains speech plus its repeat pause");
                List<int> silence = new List<int>();
                int run = 0;
                for (int sample = 0; sample <= samples.Length; sample++)
                {
                    if (sample < samples.Length && samples[sample] == 0) run++;
                    else { if (run >= 6615) silence.Add(run); run = 0; }
                }
                check(silence.Count == 3 && silence[0] == 6615 && silence[1] == 6615 && silence[2] == 110250,
                    "All active loops have exact 300/300/5000 ms pauses");
                check(samples[0] != 0 && samples[samples.Length - 110250 - 1] != 0 && samples[samples.Length - 1] == 0,
                    "Loop starts with speech and ends with precisely five seconds of silence");
            }
        }

        private static void DeckCycles(Action<bool, string> check)
        {
            // Offset the attack boundaries so a pair straddles each deck refill.
            for (int seed = 0; seed < 20; seed++)
            {
                DictationDeck deck = new DictationDeck(new Random(seed));
                HashSet<string> cycle = new HashSet<string>(), attack = new HashSet<string>();
                string previous = "";
                for (int draw = 0; draw < Expected.Length * 20; draw++)
                {
                    if (draw % Expected.Length == 0) cycle.Clear();
                    if (draw == 0 || draw % 2 == 1) { deck.BeginAttack(); attack.Clear(); }
                    DictationCard card = deck.Next();
                    check(cycle.Add(card.Id), "No repeat before all dictations are used");
                    check(attack.Add(card.Id) && previous != card.Id, "Distinct pair even across a cycle boundary");
                    previous = card.Id;
                    if ((draw + 1) % Expected.Length == 0) check(cycle.Count == Expected.Length, "Every cycle covers the complete bank");
                }
            }
        }

        private static void CurrentMix(Action<bool, string> check)
        {
            Regex arithmetic = new Regex(@"^(\d+|□) ([+−]) (\d+|□)(?: \+ (\d+))? = (\d+|□)$");
            for (int grade = 1; grade <= 3; grade++) for (int level = 1; level <= 3; level++)
            {
                TaskGenerator generator = new TaskGenerator(new Settings { Grade = grade, Level = level }, new Random(100 * grade + level));
                string previous = "";
                HashSet<string> cycle = new HashSet<string>();
                for (int attack = 0; attack < 60; attack++)
                {
                    int count = 4 + attack % 3, dictations = 0, math = 0, syllables = 0, choices = 0;
                    generator.BeginAttack(count);
                    HashSet<string> ids = new HashSet<string>();
                    for (int task = 0; task < count; task++)
                    {
                        Exercise exercise = generator.Next();
                        string subject = exercise.Kind == "syllables" || exercise.Kind == "choice" ? "russian" : exercise.Kind;
                        check(subject != previous, "Subjects alternate within and across complete attacks");
                        previous = subject;
                        check(exercise.Matches(exercise.Answer), "Every generated answer is accepted");
                        switch (exercise.Kind)
                        {
                            case "dictation":
                                dictations++;
                                if (cycle.Count == Expected.Length) cycle.Clear();
                                check(ids.Add(exercise.DictationResource) && cycle.Add(exercise.DictationResource), "Actual attacks use a full distinct dictation deck");
                                break;
                            case "syllables":
                                syllables++;
                                string[] syllableLines = exercise.Text.Split('\n');
                                string[] answerWords = exercise.Answer.Split(' ');
                                check(syllableLines.Length == 2 && answerWords.Length == 2 &&
                                    syllableLines[0].Split('+').Length == 3 && syllableLines[1].Split('+').Length == 2 &&
                                    syllableLines[0].Replace("+", "").Replace(" ", "") == answerWords[0] &&
                                    syllableLines[1].Replace("+", "").Replace(" ", "") == answerWords[1],
                                    "Current syllable task spells two words with three plus two syllables");
                                break;
                            case "choice": choices++; check(exercise.Choice != null, "Current multiple-choice task"); break;
                            case "math":
                                math++;
                                int answer = Int32.Parse(exercise.Answer, CultureInfo.InvariantCulture);
                                Match formula = arithmetic.Match(exercise.Text);
                                bool newAddition = exercise.Question.Length == 0 && exercise.Instruction == "Реши пример" &&
                                    formula.Success && formula.Groups[2].Value == "+" && !formula.Groups[4].Success &&
                                    formula.Groups[1].Value != "□" && formula.Groups[3].Value != "□" && formula.Groups[5].Value == "□";
                                check(newAddition ? answer >= 6 && answer <= 15 : answer >= 0 && answer <= 10,
                                    "Only new ordinary two-addend sums reach fifteen; other forms keep the original range");
                                if (exercise.Question.Length == 0)
                                {
                                    check(formula.Success, "Only current addition, subtraction and missing-number forms");
                                    if (exercise.Instruction == "Реши пример" && formula.Groups[2].Value == "+")
                                    {
                                        int left = Int32.Parse(formula.Groups[1].Value), right = Int32.Parse(formula.Groups[3].Value);
                                        if (newAddition)
                                            check(left >= 5 && left <= 14 && right >= 1 && right <= 9 && left + right == answer,
                                                "New ordinary sums use the intended operands and exact answer");
                                        else
                                        {
                                            int third = Int32.Parse(formula.Groups[4].Value);
                                            check(left >= 1 && left <= 3 && right >= 1 && right <= 3 && third >= 1 && third <= 3 &&
                                                left + right + third == answer, "Original addition keeps three small positive addends");
                                        }
                                    }
                                }
                                break;
                            default: check(false, "Inactive exercise reached current runtime: " + exercise.Kind); break;
                        }
                    }
                    check(dictations == 2 && math == (count == 6 ? 2 : 1) && syllables + choices == (count == 4 ? 1 : 2),
                        "Exact four/five/six task mix");
                    if (count >= 5) check(syllables == 1 && choices == 1, "Five/six tasks include both Russian formats");
                }
            }
            foreach (int count in new int[] { 0, 3, 7 })
            {
                bool rejected = false;
                try { new TaskGenerator(new Settings()).BeginAttack(count); }
                catch (ArgumentOutOfRangeException) { rejected = true; }
                check(rejected, "Only four to six tasks are accepted");
            }
        }
    }
}
