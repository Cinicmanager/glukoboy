using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Bubliklyuk
{
    internal sealed class DictationHistory
    {
        internal const int Window = 10;
        private readonly string path, bank;
        private readonly Dictionary<string, DictationCard> cards = new Dictionary<string, DictationCard>();

        internal DictationHistory(string path)
        {
            this.path = path;
            foreach (DictationCard card in DictationBank.All) cards.Add(card.Id, card);
            List<string> ids = new List<string>(cards.Keys);
            ids.Sort(StringComparer.Ordinal);
            bank = Hash(String.Join(",", ids.ToArray()));
        }

        private static string Hash(string text)
        {
            using (SHA256 algorithm = SHA256.Create())
                return Convert.ToBase64String(algorithm.ComputeHash(Encoding.ASCII.GetBytes(text)));
        }

        internal void Load(List<DictationCard> remaining, Queue<string> recent)
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 16384) return;
                string[] lines = File.ReadAllLines(path, Encoding.ASCII);
                if (lines.Length != 4 || lines[3] != Hash(lines[0] + ":" + lines[1] + ":" + lines[2])) return;
                string[] tail = lines[1].Split(',');
                if (tail.Length > Window || new HashSet<string>(tail).Count != tail.Length) return;
                // A changed bank starts a fresh shuffle but keeps familiar IDs out of the head.
                foreach (string id in tail) if (cards.ContainsKey(id)) recent.Enqueue(id);
                if (lines[0] != bank || lines[2].Length == 0) return;
                string[] rest = lines[2].Split(',');
                if (new HashSet<string>(rest).Count != rest.Length ||
                    !Array.TrueForAll(rest, cards.ContainsKey)) return;
                foreach (string id in rest) remaining.Add(cards[id]);
            }
            catch (Exception ex) { Diag.Log("DictationHistory.Load", ex); }
        }

        internal void Save(List<DictationCard> remaining, Queue<string> recent)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string tail = String.Join(",", recent.ToArray());
                string rest = String.Join(",", remaining.ConvertAll(c => c.Id).ToArray());
                string checksum = Hash(bank + ":" + tail + ":" + rest);
                File.WriteAllLines(temp, new string[] { bank, tail, rest, checksum }, Encoding.ASCII);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception ex)
            {
                Diag.Log("DictationHistory.Save", ex);
                try { File.Delete(temp); }
                catch (Exception cleanup) { Diag.Log("DictationHistory.Cleanup", cleanup); }
            }
        }
    }
}
