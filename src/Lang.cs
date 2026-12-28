namespace Meong
{
    /// <summary>The language of everything Meong itself shows. English unless the user picked Indonesian; what the AI answers in is a setting of the CLI.</summary>
    static class L
    {
        public static bool En = true;
        public static string T(string en, string id) { return En ? en : id; }
    }
}
