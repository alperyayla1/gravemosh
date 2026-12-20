namespace Ruckus
{
    /// <summary>Two-language text. English is the default, Turkish is optional (Settings.lang = 1).</summary>
    public static class Loc
    {
        public static bool TR => Game.Settings != null && Game.Settings.lang == 1;
        public static string S(string en, string tr) => TR ? tr : en;
        /// <summary>Upper-case with Turkish rules when Turkish is active (i -> İ, ı -> I).</summary>
        public static string Up(string s)
        {
            if (s == null) return "";
            if (TR) s = s.Replace('i', 'İ').Replace('ı', 'I');
            return s.ToUpperInvariant();
        }
    }

    /// <summary>A localized string that converts to the current language wherever a string is expected.</summary>
    public struct LStr
    {
        public string en, tr;
        public LStr(string en, string tr) { this.en = en; this.tr = tr; }
        public override string ToString() => Loc.TR ? tr : en;
        public static implicit operator string(LStr s) => s.ToString();
    }
}
