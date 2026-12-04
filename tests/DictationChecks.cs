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
            "кора", "гора", "нора", "пила", "дуга"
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
            "17a8f043703d34ffa7e3cfd23f79ad5bfb72b144572be028fb348b899302422c"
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
            check(DictationBank.All.Count == 20, "Exactly twenty approved dictations");
            HashSet<string> texts = new HashSet<string>(), keys = new HashSet<string>();
            for (int i = 0; i < Expected.Length; i++)
            {
                DictationCard card = DictationBank.All[i];
                string id = (i + 1).ToString("00", CultureInfo.InvariantCulture);
                check(card.Id == id && card.Text == Expected[i] && texts.Add(card.Text), "Manifest text and ID " + id);
                check(card.Resource == "dictation-" + id + ".wav", "Matching recording name " + id);
                check(Regex.IsMatch(card.Text, @"^[а-яё]{4}$"), "Exactly one four-letter word per dictation");
                check(Regex.Matches(card.Text, "[аеёиоуыэюя]").Count == 2, "Exactly two vowel nuclei per dictation");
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
                        "Audio exactly matches whole-word manifest: " + DictationBank.All[i].Id);
                short[] samples = PcmSamples(wav, check);
                check(samples.Length > 5 * 22050, "Each loop contains speech plus its repeat pause");
                List<int> silence = new List<int>();
                int run = 0;
                for (int sample = 0; sample <= samples.Length; sample++)
                {
                    if (sample < samples.Length && samples[sample] == 0) run++;
                    else { if (run >= 22050) silence.Add(run); run = 0; }
                }
                check(silence.Count == 1 && silence[0] == 5 * 22050,
                    "Only one five-second pause in each whole-word loop, without introduction");
                check(samples[0] != 0 && samples[samples.Length - 5 * 22050 - 1] != 0 && samples[samples.Length - 1] == 0,
                    "Loop starts with speech and ends with precisely five seconds of silence");
            }
        }

        private static void DeckCycles(Action<bool, string> check)
        {
            // Offset the attack boundaries so a pair straddles each 20-card refill.
            for (int seed = 0; seed < 20; seed++)
            {
                DictationDeck deck = new DictationDeck(new Random(seed));
                HashSet<string> cycle = new HashSet<string>(), attack = new HashSet<string>();
                string previous = "";
                for (int draw = 0; draw < 200; draw++)
                {
                    if (draw % 20 == 0) cycle.Clear();
                    if (draw == 0 || draw % 2 == 1) { deck.BeginAttack(); attack.Clear(); }
                    DictationCard card = deck.Next();
                    check(cycle.Add(card.Id), "No repeat before all twenty dictations are used");
                    check(attack.Add(card.Id) && previous != card.Id, "Distinct pair even across a cycle boundary");
                    previous = card.Id;
                    if (draw % 20 == 19) check(cycle.Count == 20, "Every cycle covers the complete bank");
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
                                if (cycle.Count == 20) cycle.Clear();
                                check(ids.Add(exercise.DictationResource) && cycle.Add(exercise.DictationResource), "Actual attacks use a full distinct dictation deck");
                                break;
                            case "syllables":
                                syllables++;
                                check(exercise.Text.Split('+').Length == 3 && exercise.Answer.Length <= 6, "Only current short three-syllable words");
                                break;
                            case "choice": choices++; check(exercise.Choice != null, "Current multiple-choice task"); break;
                            case "math":
                                math++;
                                int answer = Int32.Parse(exercise.Answer, CultureInfo.InvariantCulture);
                                check(answer >= 0 && answer <= 10, "Only current first-grade math range");
                                if (exercise.Question.Length == 0)
                                {
                                    Match formula = arithmetic.Match(exercise.Text);
                                    check(formula.Success, "Only current addition, subtraction and missing-number forms");
                                    if (exercise.Instruction == "Реши пример" && formula.Groups[2].Value == "+")
                                        check(formula.Groups[4].Success && Int32.Parse(formula.Groups[1].Value) <= 3 &&
                                            Int32.Parse(formula.Groups[3].Value) <= 3 && Int32.Parse(formula.Groups[4].Value) <= 3,
                                            "Addition keeps three small addends");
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
