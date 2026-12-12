using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

sealed partial class Presence
{
    void StartBridge()
    {
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        var ui = SynchronizationContext.Current;
        var thread = new Thread(() => {
            var reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
            var writer = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            string input;
            while ((input = reader.ReadLine()) != null) {
                string output = null;
                string message = input;
                ui.Send(_ => {
                    try {
                        var request = Json.Deserialize<Dictionary<string, object>>(message);
                        lock (profile.Gate) output = Json.Serialize(new { data = Bridge(request) });
                    } catch (Exception e) {
                        output = Json.Serialize(new { error = e.Message });
                    }
                }, null);
                writer.WriteLine(output);
            }
            ui.Post(_ => Quit(), null);
        }) { IsBackground = true };
        thread.Start();
    }

    object Bridge(Dictionary<string,object> request)
    {
        var action = Value(request,"action");
        var model = Value(request,"model");
        var data = profile.Data;
        switch(action) {
            case "toggle": Toggle(); break;
            case "reconnect": reconnect = true; break;
            case "quit": Quit(); return true;
            case "language": SetLanguage(Value(request,"value") == "ru" ? "ru" : "en"); break;
            case "startup": if(StartsWithWindows()!=Flag(request,"value"))SetStartup();break;
            case "settings":
                bool value = Flag(request,"value");
                switch(Value(request,"key")) {
                    case "descriptions": data.Descriptions=value;break;
                    case "notifications": data.Notifications=value;break;
                    case "autoShow": data.AutoShow=value;break;
                    default: throw new ArgumentException("Unknown setting");
                }
                break;
            case "category":
                var category=Value(request,"key");
                if(!Profile.Categories.Contains(category))throw new ArgumentException("Unknown category");
                data.Hidden.Remove(category);
                if(!Flag(request,"value"))data.Hidden.Add(category);
                break;
            case "personalMove":
                List<Badge> ordered;
                int position;
                if(!data.Personal.TryGetValue(model,out ordered) || !int.TryParse(Value(request,"index"),out position) || position<0 || position>=ordered.Count)
                    throw new ArgumentException("Unknown badge");
                MoveBadge(ordered,ordered[position],Flag(request,"down")?1:-1);
                break;
            case "personal":
                if(!data.Models.ContainsKey(model))throw new ArgumentException("Unknown model");
                List<Badge> badges;
                if(!data.Personal.TryGetValue(model,out badges))data.Personal[model]=badges=new List<Badge>();
                int index=int.Parse(Value(request,"index"));
                if(index < -1 || index >= badges.Count) throw new ArgumentException("Unknown badge");
                if(Flag(request,"remove")) { if(index>=0)badges.RemoveAt(index); break; }
                var item=(Dictionary<string,object>)request["badge"];
                var name=Profile.Clean(Value(item,"Name"));
                var shortName=Profile.Clean(Value(item,"Short"));
                string description=Value(item,"Description"), glyph=Value(item,"Icon");
                if(!ValidBadgeName(name)||!ValidBadgeName(shortName)||description.Length>200||!BadgeIcons.Contains(glyph))
                    throw new ArgumentException("Enter English names (1–48 characters) and a description up to 200 characters.");
                var badge=new Badge {Name=name,Short=shortName,Description=description,Icon=glyph,
                    Visible=Flag(item,"Visible"),Pinned=Flag(item,"Pinned"),Order=index<0?badges.Count:int.Parse(Value(item,"Order"))};
                if(index<0)badges.Add(badge);else badges[index]=badge;
                break;
            case "award":
            case "awardAll":
                if(model!=""&&!data.Models.ContainsKey(model))throw new ArgumentException("Unknown model");
                var target = model.Length == 0 ? null : model;
                var unlocked=profile.Collection(target).Where(a=>(a.Category=="Model")== (target!=null) && profile.Unlocked(a,target)>0).ToArray();
                if(action=="awardAll") {
                    foreach(var award in unlocked)profile.Preference(award,target).Visible=Flag(request,"value");
                    break;
                }
                var selected=unlocked.FirstOrDefault(a=>profile.Key(a,target)==Value(request,"key"));
                if(selected==null)throw new ArgumentException("Unknown or locked achievement");
                var prefs=profile.Preference(selected,target);
                var field=Value(request,"field");
                if(field=="visible")prefs.Visible=Flag(request,"value");
                if(field=="pinned")prefs.Pinned=Flag(request,"value");
                if(field=="move")MoveBadge(unlocked.Select(a=>profile.Preference(a,target)),prefs,Flag(request,"value")?1:-1);
                break;
            case "snapshot": return Snapshot();
            case "openGuide":
                using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AchievementGuide) { UseShellExecute = true })) { }
                return Snapshot();
            default: throw new ArgumentException("Unknown command");
        }
        profile.Save();
        if(lastActivity is Dictionary<string,object>) {
            var activity=(Dictionary<string,object>)lastActivity;
            activity.Remove("state");
            ((Dictionary<string,string>)activity["assets"]).Remove("large_text");
            Decorate(activity, previewIds);
            preview=activity;
        }
        Update();
        return Snapshot();
    }

    string[] previewIds = new string[0];
    internal static readonly string[] BadgeIcons = Profile.Icons.Concat(new[]{"diamond","crown","moon","sun","calendar","infinity","clock","master"}).ToArray();
    static bool ValidBadgeName(string value) {
        return value.Length<=48 && System.Text.RegularExpressions.Regex.IsMatch(value,@"^[A-Za-z0-9][A-Za-z0-9 .&'/-]*$");
    }
    static string Value(Dictionary<string,object> fields,string key) {
        object value;
        return fields.TryGetValue(key,out value)?Convert.ToString(value):"";
    }
    static bool Flag(Dictionary<string,object> fields,string key) {
        bool flag; return bool.TryParse(Value(fields,key),out flag)&&flag;
    }
    object Snapshot()
    {
        var data=profile.Data;
        var all=profile.Stats("All");
        var top=profile.Top();
        return new {
            enabled, connected=discordConnected, language=useRussian?"ru":"en", startup=StartsWithWindows(),
            data.Models, data.Personal, data.Hidden, data.AutoShow, data.Descriptions, data.Notifications,
            icons=BadgeIcons, presets=Profile.Standard,
            activity=enabled?preview:null, badges=enabled?previewBadges:new List<Badge>(),
            awards=new string[]{null}.Concat(data.Models.Keys).SelectMany(model=>profile.Collection(model)
                .Where(a=>(a.Category=="Model")== (model!=null)).Select(a=>{
                    Award award;
                    var key=profile.Key(a,model);
                    data.Awards.TryGetValue(key,out award);
                    var pref=profile.Preference(a,model);
                    return new { key, id=a.Id, model, name=a.Name, category=a.Category, condition=a.Condition, icon=a.Icon,
                        progress=a.Progress,target=a.Levels[Math.Min(a.Level,a.Levels.Length-1)], level=profile.Unlocked(a,model),
                        earned=award==null?null:award.Earned.ToString("yyyy-MM-dd"), visible=pref.Visible,pinned=pref.Pinned, order=pref.Order, dynamic=a.Dynamic };
                })).ToArray(),
            total=UsageSnapshot(all), codex=UsageSnapshot(profile.Stats("Codex")), openCode=UsageSnapshot(profile.Stats("OpenCode")),
            perModel=data.Models.Keys.ToDictionary(id=>id,id=>UsageSnapshot(profile.Stats(id))),
            top=top==null?null:data.Models[top]
        };
    }

    static object UsageSnapshot(Usage u) {
        return new { seconds=u.Seconds, current=u.Current, record=u.Record, days=u.Days.Count,
            first=u.Days.Count==0?null:u.First.ToString("yyyy-MM-dd"), last=u.Days.Count==0?null:u.Last.ToString("yyyy-MM-dd"),
            graph=Enumerable.Range(0,28).Select(i=>{
                var date=DateTime.Today.AddDays(i-27);long seconds;u.Days.TryGetValue(date,out seconds);
                return new {date=date.ToString("yyyy-MM-dd"),seconds};
            }).ToArray() };
    }
}
