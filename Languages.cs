using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class Languages
{
    sealed class Pack
    {
        public string Name { get; set; }
        public Dictionary<string,string> Messages { get; set; }
    }
    static readonly List<string> ids = new List<string> { "zh", "en" };
    static readonly List<string> names = new List<string> { "简体中文", "English" };
    static readonly List<Pack> packs = new List<Pack> { null, null };
    internal static int Index { get; private set; }
    internal static string Id { get { return ids[Index]; } }
    internal static string[] Names { get { return names.ToArray(); } }

    static bool Compatible(string key, string value)
    {
        if (String.IsNullOrWhiteSpace(value) || value.Length > 2000 || key.Split(';').Length != value.Split(';').Length)
            return false;
        Func<string,string[]> fields = s => Regex.Matches(s, @"\{[^{}]*\}").Cast<Match>().Select(m => m.Value).OrderBy(x => x).ToArray();
        return fields(key).SequenceEqual(fields(value)) && key.Count(c => c == '{' || c == '}') ==
            value.Count(c => c == '{' || c == '}');
    }

    static Pack Parse(string json)
    {
        var p = new JavaScriptSerializer { MaxJsonLength = 262144, RecursionLimit = 5 }.Deserialize<Pack>(json);
        if (p == null || String.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 24 || p.Name.Any(Char.IsControl) ||
            p.Messages == null || !p.Messages.All(kv => Compatible(kv.Key, kv.Value))) throw new InvalidDataException();
        return p;
    }

    internal static void Load(bool testing)
    {
        if (testing) return;
        string folder = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "languages"));
        try
        {
            if (!Directory.Exists(folder)) return;
            LocalStore.CheckPath(folder);
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*.json").Take(32))
            {
                string id = Path.GetFileNameWithoutExtension(file.Name);
                if (!Regex.IsMatch(id, @"^[a-z]{2,3}(-[A-Za-z0-9]{2,8})?$") || ids.Contains(id) ||
                    file.Length > 262144 || (file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                try
                {
                    var p = Parse(File.ReadAllText(file.FullName));
                    if (names.Contains(p.Name)) continue;
                    ids.Add(id);
                    names.Add(p.Name);
                    packs.Add(p);
                }
                catch (Exception) { }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void Select(int index) { Select(ids[index]); }

    internal static void Select(string id)
    {
        int index = ids.IndexOf(id);
        Index = index < 0 ? 1 : index;
        Strings.English = Index != 0;
    }

    internal static string Text(string key, string fallback)
    {
        var p = packs[Index];
        string result;
        return p != null && key != null && p.Messages.TryGetValue(key, out result) ? result : fallback;
    }

    internal static void Check()
    {
        if (Compatible("a;b", "a") || Compatible("item {0}", "item {1}") || !Compatible("A {0}", "B {0}"))
            throw new Exception("Translation structure");
        string sample = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "languages", "es.json"));
        var pack = Parse(File.ReadAllText(sample));
        if (pack.Messages["搜索"] != "Buscar") throw new Exception("Language sample");
    }
}
