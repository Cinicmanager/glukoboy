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
            "лапа", "жаба", "шуба", "вата", "репа",
            "пена", "сито", "сено", "море", "поле",
            "бусы", "ноты", "лужа", "лыжи", "коса",
            "кора", "гора", "нора", "пила", "дуга",
            "сапоги", "собака", "корова", "ворона", "сорока",
            "малина", "бананы", "лимоны", "молоко", "кубики",
            "лопата", "панама", "ракета", "монета", "бумага",
            "вагоны", "ворота", "колено", "полено", "погода"
        };
        // SHA-256 values from tools/audio/dictation-manifest.json (2026-12-05). These also
        // detect swapped recordings even when their duration and pauses look valid.
        private static readonly string[] AudioHashes = {
            "ba48fc2c2ca2841446cc478ff8746e169d2a8be7f2686d6e75792eea2492bad9",
            "cbcaed1f8e79d278552d8b6afd33912672915011ef97e212bcb3b6473f1e6ae3",
            "fa0c5323a945fce1646b4073c84c62e94000ac8c466a3ff867ec8efc9e7df61a",
            "0b7442133075213ad23b33baabe89ad7e3f5bfe27155162beb39ccb036423d17",
            "88114bcff63683378fa36f445c401387abda0c93ecabc24dda236751c279972f",
            "ba8a0dbdd56f57133f3eab710ac84197363ce1015a9d3327f976b6ff1c92dd01",
            "ec62e1f687ce3160706e596acc6152d8c46f916b8f6a065a86dfc4f331a6603f",
            "ec3a21ef5752e5fcf85f56118497a08b617bfc93615d7321a11a6fa2b692b9e3",
            "d6c785571feb4ad9df2ab5ca3d551e677ebf46ef040549db51e0ea71205e549b",
            "9dd680a0cdc82c01a99a59bae05900243f5cf41ac1e61facde376c4e2f16ee8d",
            "e43c6fa40e8668bfc40fc5c33a68eecea49b97e1c4add7c379924d81df15b7e8",
            "33a0f1fe60b851cd90b289da93d91e600229170a4f9b02d7efdf69f0a9b2f61b",
            "c97ea80791b343b81420071466b8c58c41d4df15fc346e4f6e995928cf5a9f6b",
            "268a68cf793c5ba7e900ebda222d3e90a4e0ee63233aebca33bb2fcc91036c23",
            "0de559c8f3c32fa5759a447f1c4ee57b12895eac1f2fc99fab51994ae29cc42f",
            "f083c3ed1457e05bb17f0a281255da2d8c8fda62fbfffde619c0904f5453b100",
            "e4f118bc12aeafca70a4f38fbe18f1f3549c623724fabd3f908678f47afafeae",
            "7fabbac76c2017b0a7a9eec3dcd400ca4cee0cff6674cae091cd85eee13068a5",
            "9c297bbd90b97a8629836ec8d7f271205659ca8f4f4df34bdd5851d5e4ab7344",
            "17a8f043703d34ffa7e3cfd23f79ad5bfb72b144572be028fb348b899302422c",
            "4533fe1aed76dbf1c001d6c0da011f83e926b86ff521e400620a1d24066e7705",
            "4c8d495e282e764b212dc8d70134fe111fdf3115e573b8fb6a006adbf78e44c5",
            "8ea01db81d96f40272377d15116fe6041e48923ff15c8eaa795606e0d925be82",
            "26a7acab1126fcaaf9c5c31bf29a1db5074df952f86f6241bb1ea1f94c1c731e",
            "718e54f33879f808d73a132161b38815460f2631307e3ab4add8f11668381722",
            "7332084204524c4bdf427e723d95fae210c98300cfbdc9241a606baaea63faf0",
            "7dd2272a096a66875bf972c32dc818b4bc27ae63ac482ad74e1f8b4b43aee3b2",
            "a1f37ee75ad5f6c6327ba8626fe367f929aac9f04d3f8b61f4e837e06c78f86d",
            "b5b4c5f4ba16245c3c846a63505f7d91c5001e6b08d7f6b21885392b252cb0ac",
            "5cf0beee4bbeb3d6cc0c3ad4bd4869be8f9967adc2cbea042636d307ffdba012",
            "b39a0cc7bdecfd51fb34ae0a72e4443a5ccb44d9e1b1cd0502fe13a7042b0334",
            "4a9b2d980dfeaf83e272090d20a1e8069b339b58588336a8d2b8fff839d5dfb0",
            "ff4c7ffaffffd90fc88ebc255498ec1652c30ba63724355a7e64b425a24854dc",
            "cb68672705ce0de5979307ad0115ebb069d37d35c30bf0dcba20be535ac6a8be",
            "ea640689741ba6f7820bf3bb2fee5bedbd4a072b8c64a1e3dea6c8113f7732e1",
            "11730000cfdc14bdfbd7db9a92674d85422df9e17d7d36ef559b34ce47dbf2ef",
            "45e7d2355f078a925ceaa5190d895dd11a4695c1efc8c968147bd5bf66fdcc2a",
            "f2a6251e3c3899e8655477bffe4748bbc980acb0ac85751fcb97e3e5fdd57fee",
            "f733393a4b12336a8cb0d8b10e8cd1c093f92010ca463617ffc25de40c5c25ed",
            "c99387bf2371f736c34bfd359752a98aa132a91098ec0842f1a9f11165e9341c"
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
            check(DictationBank.All.Count == 40, "Twenty preserved plus twenty new approved dictations");
            HashSet<string> texts = new HashSet<string>(), keys = new HashSet<string>();
            for (int i = 0; i < Expected.Length; i++)
            {
                DictationCard card = DictationBank.All[i];
                string id = (i + 1).ToString("00", CultureInfo.InvariantCulture);
                check(card.Id == id && card.Text == Expected[i] && texts.Add(card.Text), "Manifest text and ID " + id);
                check(card.Resource == "dictation-" + id + ".wav", "Matching recording name " + id);
                check(Regex.IsMatch(card.Text, i < 20 ? @"^[а-яё]{4}$" : @"^[а-яё]{6}$"),
                    "One four-letter original or six-letter new word per dictation");
                check(Regex.Matches(card.Text, "[аеёиоуыэюя]").Count == (i < 20 ? 2 : 3),
                    "Two original or three new vowel nuclei per dictation");
                check(card.SpokenSyllables.Count == (i < 20 ? 0 : 3), "Only new words use separate spoken syllables");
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
            byte[] introWav = Resource(DictationBank.IntroResource, check);
            using (SHA256 sha = SHA256.Create())
                check(BitConverter.ToString(sha.ComputeHash(introWav)).Replace("-", "").ToLowerInvariant() ==
                    "fead5d659e35d24c69cddb89aed239074693b0e396c8f0ea33621a2138e0b34c",
                    "Approved introduction remains byte-for-byte unchanged");
            short[] intro = PcmSamples(introWav, check);
            check(intro.Length > 22050 && Array.Exists(intro, delegate(short value) { return value != 0; }),
                "Separate introduction contains speech");
            for (int i = 0; i < Expected.Length; i++)
            {
                byte[] wav = Resource(DictationBank.All[i].Resource, check);
                using (SHA256 sha = SHA256.Create())
                    check(BitConverter.ToString(sha.ComputeHash(wav)).Replace("-", "").ToLowerInvariant() == AudioHashes[i],
                        "Audio exactly matches whole-word/syllable manifest: " + DictationBank.All[i].Id);
                short[] samples = PcmSamples(wav, check);
                check(samples.Length > 5 * 22050, "Each loop contains speech plus its repeat pause");
                List<int> silence = new List<int>();
                int run = 0;
                for (int sample = 0; sample <= samples.Length; sample++)
                {
                    if (sample < samples.Length && samples[sample] == 0) run++;
                    else { if (run >= 6615) silence.Add(run); run = 0; }
                }
                check(i < 20 ? silence.Count == 1 && silence[0] == 5 * 22050 :
                    silence.Count == 3 && silence[0] == 6615 && silence[1] == 6615 && silence[2] == 5 * 22050,
                    "Whole-word loops have only the repeat pause; new loops have exact 300/300/5000 ms pauses");
                check(samples[0] != 0 && samples[samples.Length - 5 * 22050 - 1] != 0 && samples[samples.Length - 1] == 0,
                    "Loop starts with speech and ends with precisely five seconds of silence");
            }
        }

        private static void DeckCycles(Action<bool, string> check)
        {
            // Offset the attack boundaries so a pair straddles each 40-card refill.
            for (int seed = 0; seed < 20; seed++)
            {
                DictationDeck deck = new DictationDeck(new Random(seed));
                HashSet<string> cycle = new HashSet<string>(), attack = new HashSet<string>();
                string previous = "";
                for (int draw = 0; draw < 400; draw++)
                {
                    if (draw % 40 == 0) cycle.Clear();
                    if (draw == 0 || draw % 2 == 1) { deck.BeginAttack(); attack.Clear(); }
                    DictationCard card = deck.Next();
                    check(cycle.Add(card.Id), "No repeat before all forty dictations are used");
                    check(attack.Add(card.Id) && previous != card.Id, "Distinct pair even across a cycle boundary");
                    previous = card.Id;
                    if (draw % 40 == 39) check(cycle.Count == 40, "Every cycle covers the complete bank");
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
                                if (cycle.Count == 40) cycle.Clear();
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
