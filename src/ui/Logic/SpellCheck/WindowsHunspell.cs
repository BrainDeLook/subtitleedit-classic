using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Logic.SpellCheck
{
    public class WindowsHunspell : Hunspell
    {
        private NHunspell.Hunspell _hunspell;

        public WindowsHunspell(string affDictionary, string dicDictionary)
        {
            // NHunspell's native backend recognizes microsoft-cp1251. Latin-1
            // round-trips the affix bytes while rewriting only the ASCII SET name.
            var latin1 = Encoding.GetEncoding(28591);
            var affix = latin1.GetString(File.ReadAllBytes(affDictionary));
            affix = Regex.Replace(affix, @"^(SET[ \t]+)(?i:cp1251|windows-1251)(?=[ \t]*\r?$)",
                "$1microsoft-cp1251", RegexOptions.Multiline | RegexOptions.CultureInvariant);
            _hunspell = new NHunspell.Hunspell(latin1.GetBytes(affix), File.ReadAllBytes(dicDictionary));
        }

        public override bool Spell(string word)
        {
            return _hunspell.Spell(word);
        }

        public override List<string> Suggest(string word)
        {
            string filtered = Regex.Replace(word, @"\p{Cs}", "");
            var list = _hunspell.Suggest(filtered);
            AddIShouldBeLowercaseLSuggestion(list, filtered);
            return list;
        }

        public override void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_hunspell != null && !_hunspell.IsDisposed)
                {
                    _hunspell.Dispose();
                }
                _hunspell = null;
            }
        }

    }
}
