using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class Badge
{
    public string Name { get; set; }
    public string Short { get; set; }
    public string Description { get; set; }
    public string Icon { get; set; }
    public bool Visible { get; set; }
    public bool Pinned { get; set; }
    public int Order { get; set; }
    internal string Hint { get { return Name + "\n" + Description; } }
}

internal sealed class Span
{
    public long Start { get; set; }
    public long End { get; set; }
}

internal sealed class Ledger
{
    public Dictionary<string, List<Span>> Tracks = new Dictionary<string, List<Span>>();
    public Dictionary<string, string> Models = new Dictionary<string, string>();
    public Dictionary<string, List<Badge>> Personal = new Dictionary<string, List<Badge>>();
    public Dictionary<string, Badge> Display = new Dictionary<string, Badge>();
    public Dictionary<string, Award> Awards = new Dictionary<string, Award>();
    public List<string> Hidden = new List<string>();
    public bool AutoShow = true;
    public bool Descriptions = true;
    public bool Notifications;
    public long Since { get; set; }
}

internal sealed class Award
{
    public int Level { get; set; }
    public DateTime Earned { get; set; }
}

internal sealed class Usage
{
    internal readonly SortedDictionary<DateTime, long> Days = new SortedDictionary<DateTime, long>();
    internal long Seconds;
    internal int Current, Record, Gap;
    internal bool Night, Morning;
    internal DateTime First, Last;

    internal static List<Span> Merge(IEnumerable<Span> spans)
    {
        var merged = new List<Span>();
        foreach (var span in spans.OrderBy(s => s.Start)) {
            var tail = merged.LastOrDefault();
            if (tail == null || tail.End < span.Start) merged.Add(new Span { Start = span.Start, End = span.End });
            else tail.End = Math.Max(tail.End, span.End);
        }
        return merged;
    }

    internal Usage(IEnumerable<Span> spans, DateTime today)
    {
        foreach (var span in Merge(spans)) {
            Seconds += span.End - span.Start;
            var at = DateTimeOffset.FromUnixTimeSeconds(span.Start);
            var end = DateTimeOffset.FromUnixTimeSeconds(span.End);
            while (at < end) {
                var local = at.LocalDateTime;
                var day = local.Date;
                var boundary = new DateTimeOffset(day.AddDays(1));
                var stop = boundary < end ? boundary : end;
                if (stop <= at) break;
                long length = (long)(stop - at).TotalSeconds;
                long count;
                Days.TryGetValue(day, out count);
                Days[day] = count + length;
                Night |= local.Hour < 5;
                Morning |= local.Hour < 8 && stop > new DateTimeOffset(day.AddHours(5));
                at = stop;
            }
        }
        int run = 0;
        foreach (var date in Days.Keys) {
            if (run == 0) First = date;
            else Gap = Math.Max(Gap, (date - Last).Days - 1);
            run = run != 0 && date == Last.AddDays(1) ? run + 1 : 1;
            Record = Math.Max(Record, run);
            Last = date;
        }
        if (Last == today || Last == today.AddDays(-1)) Current = run;
    }
}

internal sealed class Achievement
{
    internal readonly string Id, Category, Name, Short, Condition, Icon;
    internal readonly int[] Levels;
    internal readonly long Progress;
    internal readonly bool Dynamic;
    internal Achievement(string id, string category, string name, string brief, string condition, string icon,
        long progress, int[] levels, bool dynamic = false)
    {
        Id = id; Category = category; Name = name; Short = brief; Condition = condition;
        Icon = icon; Progress = progress; Levels = levels; Dynamic = dynamic;
    }
    internal int Level { get { return Levels.Count(n => Progress >= n); } }
    internal string Hint { get { return Name + "\n" + Condition + "\n" + Progress + " / " + Levels[Math.Min(Level, Levels.Length - 1)]; } }
}

internal sealed class Profile
{
    internal readonly object Gate = new object();
    readonly string file;
    string saved;
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    internal readonly Ledger Data;
    internal static readonly string[] Categories = { "Personal", "Model", "Activity", "Streaks", "Milestones", "Special" };
    internal static readonly string[] Standard = { "Favorite", "Daily Driver", "Deep Thinker", "Speed Demon", "Creative Choice", "Experimental" };
    internal static readonly string[] Icons = { "heart", "link", "flame", "bolt", "star", "orbit" };
    static readonly int[] Streaks = { 3, 7, 14, 30, 60, 100, 365 };
    internal static Profile Open(string home, string legacyDirectory)
    {
        var directory = Path.Combine(home, ".coding-presence");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "profile.json");
        if (File.Exists(file) || File.Exists(file + ".bak")) return new Profile(file);

        var legacy = new List<string> { Path.Combine(legacyDirectory, "profile.json") };
        var packages = Path.Combine(Path.GetDirectoryName(legacyDirectory), "Packages");
        if (Directory.Exists(packages)) {
            foreach (var package in Directory.EnumerateDirectories(packages, "OpenAI.Codex_*"))
                legacy.Add(Path.Combine(package, @"LocalCache\Local\CodingPresence\profile.json"));
        }
        return new Profile(file, legacy.SelectMany(path => new[] { new FileInfo(path), new FileInfo(path + ".bak") })
            .Where(info => info.Exists).OrderByDescending(info => info.LastWriteTimeUtc).Select(info => info.FullName));
    }

    internal Profile(string file, IEnumerable<string> legacy = null)
    {
        this.file = file;
        foreach (string candidate in new[] { file, file + ".bak" }.Concat(legacy ?? Enumerable.Empty<string>())) {
            try { Data = json.Deserialize<Ledger>(File.ReadAllText(candidate)); if (Data != null) break; }
            catch (IOException) {} catch (UnauthorizedAccessException) {} catch (ArgumentException) {} catch (InvalidOperationException) {}
        }
        if (Data == null) Data = new Ledger();
        if (File.Exists(file)) saved = json.Serialize(Data);
        if (Data.Since == 0) { Data.Since = DateTimeOffset.UtcNow.ToUnixTimeSeconds(); Save(); }
        else if (saved == null) Save();
    }

    internal void Save()
    {
        string staged = file + ".tmp";
        var value = json.Serialize(Data);
        if (value == saved) return;
        File.WriteAllText(staged, value, new UTF8Encoding(false));
        if (File.Exists(file)) File.Replace(staged, file, file + ".bak");
        else File.Move(staged, file);
        saved = value;
    }

    internal void Record(string app, string id, string name, long begin, long end)
    {
        if (id != null && !Data.Models.ContainsKey(id)) Data.Models[id] = name;
        begin = Math.Max(begin, Data.Since);
        if (end <= begin) return;
        Add(app, begin, end);
        if (id != null) Add(app + "|" + id, begin, end);
    }

    void Add(string key, long begin, long end)
    {
        List<Span> list;
        if (!Data.Tracks.TryGetValue(key, out list)) Data.Tracks[key] = list = new List<Span>();
        var tail = list.LastOrDefault();
        if (tail == null || tail.End < begin) list.Add(new Span { Start = begin, End = end });
        else if (tail.Start <= begin) tail.End = Math.Max(tail.End, end);
        else Data.Tracks[key] = Usage.Merge(list.Concat(new[] { new Span { Start = begin, End = end } }));
    }

    internal Usage Stats(string key)
    {
        return new Usage(Data.Tracks.Where(p => key == "All" ? !p.Key.Contains("|") :
            key == p.Key || p.Key.EndsWith("|" + key, StringComparison.Ordinal))
            .SelectMany(p => p.Value), DateTime.Today);
    }

    internal string Top()
    {
        return Data.Models.Keys.Select(id => new { Id = id, Time = Stats(id).Seconds })
            .Where(item => item.Time > 0).OrderByDescending(item => item.Time).ThenBy(item => item.Id)
            .Select(item => item.Id).FirstOrDefault();
    }

    internal IEnumerable<Achievement> Collection(string model)
    {
        var all = Stats("All");
        var one = model == null ? null : Stats(model);
        int days = one == null ? 0 : one.Days.Count;
        int hours = (int)(all.Seconds / 3600);
        int age = all.Days.Count == 0 ? 0 : Math.Max(0, DateTime.Today.Year - all.First.Year -
            (DateTime.Today < all.First.AddYears(DateTime.Today.Year - all.First.Year) ? 1 : 0));
        yield return new Achievement("first", "Activity", "First Steps", "First Steps", "Use an agent on your first day", "steps", all.Days.Count, new[] {1});
        yield return new Achievement("fire", "Streaks", "On Fire", all.Current + "d streak", "Use an agent on consecutive days", "flame", all.Record, Streaks);
        yield return new Achievement("loyal", "Model", "Loyal User", "Loyal " + days + "d", "Use this model on distinct days", "link", days, Streaks);
        yield return new Achievement("dedicated", "Model", "Dedicated", "Dedicated", "Use this model on consecutive days", "bolt", one == null ? 0 : one.Record, Streaks);
        yield return new Achievement("time", "Milestones", "Time Keeper", "10h", "Spend active hours with agents", "clock", hours, new[] {10,25,50});
        yield return new Achievement("diamond", "Milestones", "Diamond", "100h", "Spend at least 100 active hours", "diamond", hours, new[] {100,250});
        yield return new Achievement("master", "Milestones", "Master", "Master", "Spend at least 500 active hours", "master", hours, new[] {500,750});
        yield return new Achievement("endless", "Milestones", "Endless", "1000h", "Spend at least 1000 active hours", "infinity", hours, new[] {1000,2000});
        yield return new Achievement("veteran", "Activity", "Veteran", "Veteran", "Use agents on at least 100 distinct days", "crown", all.Days.Count, new[] {100,200});
        yield return new Achievement("legend", "Activity", "Legend", "Legend", "Use agents on at least 365 distinct days", "star", all.Days.Count, new[] {365,730});
        yield return new Achievement("night", "Special", "Night Owl", "Night Owl", "Work between midnight and 05:00", "moon", all.Night ? 1 : 0, new[] {1});
        yield return new Achievement("early", "Special", "Early Bird", "Early Bird", "Work between 05:00 and 08:00", "sun", all.Morning ? 1 : 0, new[] {1});
        yield return new Achievement("explorer", "Activity", "Model Explorer", "Explorer", "Use five different models", "orbit", Data.Models.Keys.Count(k => Stats(k).Seconds > 0), new[] {5,10,20});
        yield return new Achievement("top", "Model", "Top Model", "Top Model", "Most active time among tracked models", "top", model != null && model == Top() ? 1 : 0, new[] {1}, true);
        yield return new Achievement("anniversary", "Special", "Anniversary", "Anniversary", "Reach a year from your first recorded use", "calendar", age, new[] {1,2,3});
        yield return new Achievement("comeback", "Special", "Comeback", "Comeback", "Return after at least 14 inactive days", "return", all.Gap, new[] {14,30,60});
        yield return new Achievement("power", "Activity", "Power User", "Power User", "Use both Codex and OpenCode", "power",
            (Stats("Codex").Seconds > 0 ? 1 : 0) + (Stats("OpenCode").Seconds > 0 ? 1 : 0), new[] {2});
    }

    internal string Key(Achievement a, string model) { return a.Category == "Model" ? a.Id + "|" + model : a.Id; }
    internal int Unlocked(Achievement a, string model)
    {
        Award award;
        return a.Dynamic ? a.Level : Data.Awards.TryGetValue(Key(a, model), out award) ? award.Level : 0;
    }
    internal Badge Preference(Achievement a, string model)
    {
        Badge badge;
        var key = Key(a, model);
        if (!Data.Display.TryGetValue(key, out badge)) Data.Display[key] = badge = new Badge { Visible = Data.AutoShow };
        return badge;
    }
    internal List<string> Earn(IEnumerable<string> models)
    {
        var result = new List<string>();
        foreach (var model in new string[] { null }.Concat(models.Where(m => m != null).Distinct())) {
            foreach (var a in Collection(model)) {
                if (a.Dynamic || a.Level == 0 || (a.Category == "Model") != (model != null)) continue;
                if (a.Level <= Unlocked(a, model)) continue;
                Data.Awards[Key(a, model)] = new Award { Earned = DateTime.Now, Level = a.Level };
                Preference(a, model);
                result.Add(a.Name);
            }
        }
        return result;
    }

    internal List<Badge> Badges(string[] models, bool idle)
    {
        var output = new List<Badge>();
        foreach (var model in new string[] { null }.Concat(models.Where(m => !idle && m != null).Distinct())) {
            List<Badge> personal;
            if (model != null && !Data.Hidden.Contains("Personal") && Data.Personal.TryGetValue(model, out personal))
                output.AddRange(personal.Where(b => b.Visible));
            foreach (var a in Collection(model)) {
                if ((a.Category == "Model") != (model != null) || Unlocked(a, model) == 0 || Data.Hidden.Contains(a.Category)) continue;
                var pref = Preference(a, model);
                if (!pref.Visible) continue;
                output.Add(new Badge { Name = a.Name, Short = a.Id == "fire" && Stats("All").Current < 3 ? "On Fire" : a.Short,
                    Description = a.Hint, Pinned = pref.Pinned, Order = pref.Order, Icon = a.Icon });
            }
        }
        return output.OrderByDescending(b => b.Pinned).ThenBy(b => b.Order).ToList();
    }

    internal static string Clean(string value)
    {
        return string.Join(" ", (value ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            .Trim();
    }

    internal static List<Badge> Fit(List<Badge> badges, out string text)
    {
        var used = new List<Badge>();
        var parts = new List<string>();
        foreach (var badge in badges) {
            string label = Clean(badge.Short);
            if (label.Length == 0) label = Clean(badge.Name);
            int remaining = badges.Count - used.Count - 1;
            Func<string,bool> fits = name => name.Length > 0 && Encoding.UTF8.GetByteCount(
                string.Join(" · ", parts.Concat(new[] { name }).Concat(remaining > 0 ? new[] { "+" + remaining } : new string[0]))) <= 127;

            if (!fits(label)) break;
            parts.Add(label);
            used.Add(new Badge { Name = label, Description = badge.Hint, Icon = badge.Icon });
        }
        if (used.Count < badges.Count) parts.Add("+" + (badges.Count - used.Count));
        text = string.Join(" · ", parts);
        return used;
    }
}
