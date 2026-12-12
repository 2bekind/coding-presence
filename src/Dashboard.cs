using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

sealed partial class Presence
{
    const string AchievementGuide = "https://2bekind.github.io/coding-presence/achievements/";
    readonly Profile profile = new Profile(Path.Combine(Data, "profile.json"));
    readonly Dictionary<string,long> collected = new Dictionary<string,long>();
    Dictionary<string,object> preview;
    List<Badge> previewBadges = new List<Badge>();
    bool reconnect;
    Form dashboard;
    string notice;
    ToolStripLabel menuConnection, menuPreview;
    ToolStripMenuItem menuCollection;

    void Collect(string app, string path, string attach, string query, Dictionary<string,string> labels, long now)
    {
        long previous;
        collected.TryGetValue(app, out previous);
        if (previous == now) return;
        long from = Math.Max(profile.Data.Since, previous == 0 ? profile.Data.Since : previous - 10);
        var rows = Database.One(path, attach, "select coalesce(group_concat(coalesce(model,'') || '|' || started || '|' || ended,char(10)),'') from (" +
            query + ") where ended >= " + from + " and started <= " + now);
        if (rows == null) return;
        foreach (var row in rows.Split('\n')) {
            var fields = row.Split('|');
            long start, end;
            if (fields.Length != 3 || !long.TryParse(fields[1], out start) || !long.TryParse(fields[2], out end)) continue;
            var id = fields[0];
            var label = ModelLabel(labels, id);
            profile.Record(app, label == null ? null : id, label, start, Math.Min(end, now));
        }
        collected[app] = now;
    }

    void Decorate(Dictionary<string,object> activity, string[] ids)
    {
        foreach (var id in ids.Where(id => id != null)) {
            var name = id.Contains("/") ? ModelLabel(OpenModels, id) : ModelLabel(CodexModels, id);
            if (id != null && name != null && !profile.Data.Models.ContainsKey(id)) profile.Data.Models[id] = name;
        }
        var earned = profile.Earn(profile.Data.Models.Keys);
        if (profile.Data.Notifications && earned.Count > 0) notice = string.Join(" · ", earned.Distinct());
        string line;
        bool idle = activity.ContainsKey("details") && (string)activity["details"] == "All agents are asleep…";
        previewBadges = Profile.Fit(profile.Badges(ids, idle), out line);
        if (line.Length >= 2) activity["state"] = line;
        activity["buttons"] = new[] { new { label = "Info", url = AchievementGuide } };
        if (activity.ContainsKey("details") && Encoding.UTF8.GetByteCount((string)activity["details"]) > 127) {
            var first = ((string)activity["details"]).Split(new[] { " + " }, StringSplitOptions.None)[0];
            if (Encoding.UTF8.GetByteCount(first) <= 127) activity["details"] = first + (Encoding.UTF8.GetByteCount(first) <= 122 ? " · +1" : "");
            else activity.Remove("details");
        }
        if (profile.Data.Descriptions && previewBadges.Count > 0) {
            var hints = new List<string>();
            foreach (var badge in previewBadges) {
                var hint = badge.Description.Split('\n')[0];
                if (Encoding.UTF8.GetByteCount(string.Join(" · ", hints.Concat(new[] { hint }))) > 127) break;
                hints.Add(hint);
            }
            if (hints.Count > 0) ((Dictionary<string,string>)activity["assets"])["large_text"] = string.Join(" · ", hints);
        }
        profile.Save();
    }

    internal static readonly Color Black = Color.FromArgb(8,8,8), Surface = Color.FromArgb(17,17,17),
        Hover = Color.FromArgb(25,25,25), Border = Color.FromArgb(37,37,37),
        Ink = Color.FromArgb(242,242,242), Muted = Color.FromArgb(144,144,144);
    static readonly Font Body = new Font("Segoe UI", 9);
    static readonly Font Heading = new Font("Segoe UI", 12, FontStyle.Bold);
    static readonly Padding Space = new Padding(12);

    sealed class BlackMenu : ToolStripProfessionalRenderer
    {
        readonly Dictionary<ToolStripItem, double> fades = new Dictionary<ToolStripItem, double>();
        internal BlackMenu() { RoundedEdges = false; }
        internal void Animate(ContextMenuStrip menu)
        {
            var motion = new Timer { Interval = 20 };
            motion.Tick += (s,e) => {
                foreach (ToolStripItem item in menu.Items) {
                    if (!(item is ToolStripMenuItem)) continue;
                    double previous;
                    fades.TryGetValue(item, out previous);
                    double next = item.Selected ? Math.Min(1, previous + .17) : Math.Max(0, previous - .17);
                    if (next == previous) continue;
                    fades[item] = next;
                    item.Invalidate();
                }
            };
            menu.Opened += (s,e) => motion.Start();
            menu.Closed += (s,e) => { motion.Stop(); fades.Clear(); };
            menu.Disposed += (s,e) => motion.Dispose();
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Black); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Border)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            double phase;
            fades.TryGetValue(e.Item, out phase);
            if (!SystemInformation.IsMenuAnimationEnabled) phase = e.Item.Selected ? 1 : 0;
            if (phase > 0) using (var brush = new SolidBrush(Color.FromArgb((int)(255 * phase), Hover)))
                e.Graphics.FillRectangle(brush, new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height));
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Border)) e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip { BackColor = Black, ForeColor = Ink, Font = Body,
            Padding = new Padding(7), ShowCheckMargin = false, Renderer = new BlackMenu() };
        if (SystemInformation.IsMenuAnimationEnabled) ((BlackMenu)menu.Renderer).Animate(menu);
        menu.Opened += (s,e) => { int round = 2; DwmSetWindowAttribute(menu.Handle, 33, ref round, 4); };
        return menu;
    }

    ToolStripMenuItem MenuItem(string title, string glyph, Action action)
    {
        return new ToolStripMenuItem(title, Glyph(glyph, Ink), (s,e) => action()) {
            ForeColor = Ink, Padding = new Padding(2,4,10,4) };
    }

    void PopulateMenu(ContextMenuStrip menu)
    {
        var brand = new ToolStripLabel("Coding Presence") { Font = Heading, ForeColor = Ink, TextAlign = ContentAlignment.MiddleLeft, Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap() };
        menuConnection = new ToolStripLabel("Discord") { ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft };
        menuPreview = new ToolStripLabel("Current Presence") { ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft };
        menuCollection = MenuItem("Badge Collection", "diamond", () => ShowPage(1));
        foreach (var item in new[] { toggle, startup, language, english, russian, quit }) item.ForeColor = Ink;
        toggle.Image = Glyph("power", Ink);
        menu.Items.AddRange(new ToolStripItem[] { brand, menuConnection, new ToolStripSeparator(), toggle,
            MenuItem("Model Personalization", "heart", () => ShowPage(0)), menuCollection,
            MenuItem("Usage Statistics", "chart", () => ShowPage(2)), MenuItem("Appearance", "sun", () => ShowPage(3)),
            new ToolStripSeparator(), menuPreview, MenuItem("Live Preview", "orbit", () => ShowPage(4)),
            new ToolStripSeparator(), MenuItem("Settings", "gear", () => ShowPage(3)),
            MenuItem("Reconnect Discord", "return", () => { reconnect = true; Update(); }), quit });
        menu.Opening += (s,e) => {
            lock (profile.Gate) {
                menuConnection.Text = rpc.Connected ? "Discord connected" : "Discord disconnected";
                menuCollection.Text = "Badge Collection   " + (profile.Data.Awards.Count +
                    profile.Data.Models.Keys.Count(k => profile.Collection(k).Any(a => a.Dynamic && a.Level > 0)));
                var value = preview == null ? "No activity" : Convert.ToString(preview["name"]);
                menuPreview.Text = "Current Presence · " + value;
            }
        };
    }

    static Bitmap Glyph(string iconName, Color color, int size = 20)
    {
        var image = new Bitmap(size,size);
        using (var g = Graphics.FromImage(image))
        using (var p = new Pen(color,1.55f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.ScaleTransform(size/24f,size/24f);
            switch (iconName) {
                case "heart": g.DrawBeziers(p,new[] { new Point(12,20),new Point(-7,8),new Point(7,0),new Point(12,8),new Point(17,0),new Point(31,8),new Point(12,20) }); break;
                case "flame": g.DrawBeziers(p,new[] { new Point(12,21),new Point(1,21),new Point(4,11),new Point(12,3),new Point(12,11),new Point(20,9),new Point(19,16),new Point(19,21),new Point(14,22),new Point(12,21) }); break;
                case "bolt": Stroke(g,p,13,3,5,14,11,14,10,22,19,10,13,10,13,3); break;
                case "link": g.DrawEllipse(p,3,7,10,10);g.DrawEllipse(p,11,7,10,10); break;
                case "diamond": Stroke(g,p,3,9,7,4,17,4,21,9,12,21,3,9,21,9); Stroke(g,p,8,4,12,20,16,4); break;
                case "crown": Stroke(g,p,4,18,3,7,8,12,12,5,16,12,21,7,20,18,4,18); break;
                case "moon": g.DrawArc(p,3,3,18,18,15,262);g.DrawArc(p,9,0,15,15,84,172); break;
                case "sun": g.DrawEllipse(p,7,7,10,10);for(int i=0;i<8;i++){double a=i*Math.PI/4;g.DrawLine(p,12+7*(float)Math.Cos(a),12+7*(float)Math.Sin(a),12+10*(float)Math.Cos(a),12+10*(float)Math.Sin(a));}break;
                case "star": var pts = Enumerable.Range(0,10).Select(i => {double a=i*Math.PI/5-Math.PI/2;int r=i%2==0?10:4;return new PointF(12+r*(float)Math.Cos(a),12+r*(float)Math.Sin(a));}).ToArray();g.DrawPolygon(p,pts);break;
                case "orbit": g.DrawEllipse(p,7,4,10,16);g.RotateTransform(35,MatrixOrder.Append);g.TranslateTransform(9,-5,MatrixOrder.Append);g.DrawEllipse(p,2,8,20,8);break;
                case "calendar": g.DrawRectangle(p,4,6,16,14);Stroke(g,p,4,10,20,10);Stroke(g,p,8,3,8,7);Stroke(g,p,16,3,16,7);break;
                case "infinity": g.DrawBeziers(p,new[] {new Point(12,12),new Point(1,-2),new Point(0,25),new Point(12,12),new Point(24,-1),new Point(24,25),new Point(12,12)});break;
                case "clock": g.DrawEllipse(p,3,3,18,18);Stroke(g,p,12,6,12,12,16,15);break;
                case "master": Stroke(g,p,4,4,20,4,20,14,12,21,4,14,4,4,12,11,20,4);break;
                case "top": Stroke(g,p,4,16,12,6,20,16);Stroke(g,p,7,20,17,20);break;
                case "return": g.DrawArc(p,4,4,16,16,-135,285);Stroke(g,p,3,4,3,10,9,10);break;
                case "power": g.DrawArc(p,4,4,16,16,-55,290);Stroke(g,p,12,2,12,11);break;
                case "steps": Stroke(g,p,3,19,8,19,8,14,13,14,13,9,20,9);break;
                case "chart": Stroke(g,p,4,5,4,20,21,20);Stroke(g,p,7,15,11,10,15,12,20,5);break;
                case "gear": g.DrawEllipse(p,4,4,16,16);g.DrawEllipse(p,9,9,6,6);break;
                case "lock": g.DrawRectangle(p,5,11,14,9);g.DrawArc(p,8,3,8,12,180,180);break;
                default: g.DrawEllipse(p,4,4,16,16);break;
            }
        }
        return image;
    }
    static void Stroke(Graphics g, Pen p, params int[] xy)
    {
        var points = new Point[xy.Length/2];
        for (int i=0;i<points.Length;i++) points[i] = new Point(xy[2*i],xy[2*i+1]);
        g.DrawLines(p,points);
    }

    static Button ActionButton(string text, Action action)
    {
        var b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Surface, ForeColor = Ink,
            Font = Body, Margin = new Padding(0,0,6,6), Padding = new Padding(7,2,7,2) };
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.MouseOverBackColor = Hover;
        b.Click += (s,e) => action();
        return b;
    }

    static Label Caption(string text, bool strong = false)
    {
        return new Label { Text = text, ForeColor = strong ? Ink : Muted, Font = strong ? Heading : Body,
            AutoSize = true, Margin = new Padding(0,2,0,9), MaximumSize = new Size(660,0) };
    }

    static FlowLayoutPanel Flow(bool column)
    {
        return new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = column ? FlowDirection.TopDown : FlowDirection.LeftToRight,
            WrapContents = !column, AutoScroll = column, BackColor = Black, ForeColor = Ink, Padding = Space };
    }

    static ComboBox Choices(IEnumerable<string> options)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Surface, ForeColor = Ink, FlatStyle = FlatStyle.Flat, Width = 260 };
        c.Items.AddRange(options.Cast<object>().ToArray());
        if(c.Items.Count > 0)c.SelectedIndex = 0;
        return c;
    }

    void Change(Action change)
    {
        lock (profile.Gate) { change(); profile.Save(); }
        Update();
    }

    void ShowPage(int selected)
    {
        if (dashboard != null && !dashboard.IsDisposed) dashboard.Close();
        dashboard = new Form { Text = "Coding Presence", BackColor = Black, ForeColor = Ink, Font = Body,
            AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new Size(790,570), MinimumSize = new Size(600,400), StartPosition = FormStartPosition.CenterScreen, KeyPreview = true };
        dashboard.Icon = icon.Icon;
        dashboard.KeyDown += (s,e) => { if (e.KeyCode == Keys.Escape) dashboard.Close(); };
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Black };
        var nav = Flow(true); nav.Dock = DockStyle.Left; nav.Width = 174; nav.BackColor = Surface;
        nav.Controls.Add(Caption("Coding Presence", true));
        string[] names = { "Models", "Badges", "Statistics", "Settings", "Live Preview" };
        Action<int> show = index => {
            while (body.Controls.Count > 0) body.Controls[0].Dispose();
            var content = Flow(true);
            body.Controls.Add(content);
            content.Controls.Add(Caption(names[index], true));
            lock (profile.Gate) {
                if(index==0) ModelsPage(content);
                if(index==1) BadgePage(content);
                if(index==2) StatsPage(content);
                if(index==3) SettingsPage(content);
                if(index==4) PreviewPage(content);
            }
        };
        for(int i=0;i<names.Length;i++){int index=i;nav.Controls.Add(ActionButton(names[i],()=>show(index)));}
        dashboard.Controls.Add(body); dashboard.Controls.Add(nav); show(selected);
        dashboard.Show(); dashboard.Activate();
    }

    void ModelPicker(FlowLayoutPanel page, Action<string,FlowLayoutPanel> draw, bool all)
    {
        var ids = profile.Data.Models.Keys.OrderBy(id => profile.Data.Models[id]).ToList();
        if (all) ids.Insert(0,"");
        var picker = Choices(ids.Select(id => id == "" ? "Global" : profile.Data.Models[id] + "  [" + id + "]"));
        page.Controls.Add(picker);
        var section = Flow(true); section.AutoScroll = false; section.AutoSize = true; section.Dock = DockStyle.None;
        page.Controls.Add(section);
        Action refresh = () => {
            if(picker.SelectedIndex < 0)return;
            while(section.Controls.Count>0)section.Controls[0].Dispose();
            lock(profile.Gate) draw(ids[picker.SelectedIndex] == "" ? null : ids[picker.SelectedIndex],section);
        };
        picker.SelectedIndexChanged += (s,e) => refresh();
        refresh();
    }

    void ModelsPage(FlowLayoutPanel page)
    {
        if(profile.Data.Models.Count == 0) { page.Controls.Add(Caption("Detected models appear here after an agent request.")); return; }
        ModelPicker(page,(id,section) => {
            List<Badge> items;
            if(!profile.Data.Personal.TryGetValue(id,out items)) profile.Data.Personal[id] = items = new List<Badge>();
            Action render = null;
            render = () => {
                while(section.Controls.Count>0)section.Controls[0].Dispose();
                var row = Flow(false); row.AutoSize=true;row.Dock=DockStyle.None;row.Padding=Padding.Empty;
                var standard = Choices(Profile.Standard);row.Controls.Add(standard);
                row.Controls.Add(ActionButton("Add preset",()=>{
                    int i=standard.SelectedIndex;
                    Change(()=>items.Add(new Badge {Name=Profile.Standard[i],Short=Profile.Standard[i],Description="Personally assigned to this model",Icon=Profile.Icons[i],Visible=true,Order=items.Count}));
                    render();
                }));
                row.Controls.Add(ActionButton("New badge",()=>{
                    var badge = new Badge {Visible=true,Order=items.Count,Icon="heart"};
                    if(EditBadge(badge)) {Change(()=>items.Add(badge));render();}
                }));
                section.Controls.Add(row);
                foreach(var item in items.OrderBy(b=>b.Order).ToArray()) {
                    var line = BadgeRow(item.Name,item.Icon,item.Hint,true);
                    line.Controls.Add(ActionButton(item.Visible?"Visible":"Hidden",()=>{Change(()=>item.Visible=!item.Visible);render();}));
                    line.Controls.Add(ActionButton(item.Pinned?"Unpin":"Pin",()=>{Change(()=>item.Pinned=!item.Pinned);render();}));
                    line.Controls.Add(ActionButton("Edit",()=>{if(EditBadge(item)){Change(()=>{});render();}}));
                    line.Controls.Add(ActionButton("Up",()=>{Change(()=>MoveBadge(items,item,-1));render();}));
                    line.Controls.Add(ActionButton("Down",()=>{Change(()=>MoveBadge(items,item,1));render();}));
                    line.Controls.Add(ActionButton("Remove",()=>{Change(()=>items.Remove(item));render();}));
                    section.Controls.Add(line);
                }
            };
            render();
        },false);
    }

    static void MoveBadge(IEnumerable<Badge> items,Badge badge,int step)
    {
        var sorted=items.OrderBy(b=>b.Order).ToList();
        int i=sorted.IndexOf(badge), next=i+step;
        if(next<0||next>=sorted.Count)return;
        var other=sorted[next];sorted[next]=badge;sorted[i]=other;
        for(int j=0;j<sorted.Count;j++)sorted[j].Order=j;
    }

    bool EditBadge(Badge badge)
    {
        using(var form=new Form { Text="Personal badge",AutoScaleMode=AutoScaleMode.Dpi,ClientSize=new Size(400,300),
            BackColor=Black,ForeColor=Ink,FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent, ShowInTaskbar=false }) {
            var pane=Flow(true);form.Controls.Add(pane);
            var fields=new List<TextBox>();
            var labels=new[] {"Name","Short name","Description"};
            var values=new[] {badge.Name,badge.Short,badge.Description};
            for(int i=0;i<labels.Length;i++){
                pane.Controls.Add(Caption(labels[i]));
                var box=new TextBox {Width=340,BackColor=Surface,ForeColor=Ink,Text=values[i]??"",MaxLength=i==2?200:48};
                pane.Controls.Add(box);fields.Add(box);
            }
            var glyphs=Profile.Icons.Concat(new[]{"diamond","crown","moon","sun","calendar","infinity","clock","master"}).ToArray();
            var picker=Choices(glyphs);
            picker.DrawMode=DrawMode.OwnerDrawFixed;picker.ItemHeight=24;
            picker.DrawItem+=(s,e)=>{
                if(e.Index<0)return;
                e.DrawBackground();
                using(var glyph=Glyph(glyphs[e.Index],Ink))e.Graphics.DrawImage(glyph,e.Bounds.Left+5,e.Bounds.Top+2);
                TextRenderer.DrawText(e.Graphics,glyphs[e.Index],Body,new Point(e.Bounds.Left+31,e.Bounds.Top+3),Ink);
                e.DrawFocusRectangle();
            };
            picker.SelectedItem=badge.Icon; if(picker.SelectedIndex<0)picker.SelectedIndex=0;
            pane.Controls.Add(picker);
            pane.Controls.Add(ActionButton("Save",()=>{
                string name=Profile.Clean(fields[0].Text), brief=Profile.Clean(fields[1].Text);
                if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^[A-Za-z0-9][A-Za-z0-9 .&'/-]*$") ||
                    (brief.Length>0 && !System.Text.RegularExpressions.Regex.IsMatch(brief,@"^[A-Za-z0-9][A-Za-z0-9 .&'/-]*$"))) {
                    MessageBox.Show(form,"Use English letters, numbers, spaces or . & ' / - in Discord labels.","Badge name");return;
                }
                lock(profile.Gate){badge.Name=name;badge.Short=brief.Length==0?name:brief;badge.Description=fields[2].Text;badge.Icon=(string)picker.SelectedItem;}
                form.DialogResult=DialogResult.OK;
            }));
            return form.ShowDialog(dashboard)==DialogResult.OK;
        }
    }

    sealed class BadgeLine : FlowLayoutPanel
    {
        readonly ToolTip hint = new ToolTip();
        readonly Image glyph;
        internal BadgeLine(string name,string icon,string text,bool unlocked)
        {
            AutoSize=true;WrapContents=false;BackColor=Surface;Padding=new Padding(8,5,8,3);Margin=new Padding(0,0,0,5);
            glyph=Glyph(icon,unlocked?Ink:Muted);
            var pic=new PictureBox { Image=glyph,Size=new Size(20,20),Margin=new Padding(0,3,8,0) };
            var title=Caption(name); title.ForeColor=unlocked?Ink:Muted;title.MaximumSize=new Size(220,0);title.Margin=new Padding(0,5,8,3);
            Controls.Add(pic);Controls.Add(title);hint.SetToolTip(pic,text);hint.SetToolTip(title,text);
        }
        protected override void Dispose(bool disposing) { if(disposing){hint.Dispose();glyph.Dispose();}base.Dispose(disposing); }
    }

    static FlowLayoutPanel BadgeRow(string name,string icon,string hint,bool unlocked) { return new BadgeLine(name,icon,hint,unlocked); }

    void BadgePage(FlowLayoutPanel page)
    {
        var filter=Choices(new[]{"All","Unlocked","Locked","Visible"});
        page.Controls.Add(filter);
        Action refresh=null;
        ModelPicker(page,(model,section)=>{
            refresh=()=>{
                while(section.Controls.Count>0)section.Controls[0].Dispose();
                var entries=profile.Collection(model).Where(a=>model==null?a.Category!="Model":a.Category=="Model").ToArray();
                var all=entries.Where(a=>profile.Unlocked(a,model)>0).Select(a=>profile.Preference(a,model)).ToArray();
                var actions=Flow(false);actions.Dock=DockStyle.None;actions.AutoSize=true;actions.Padding=Padding.Empty;
                actions.Controls.Add(ActionButton("Show all",()=>{Change(()=>{foreach(var badge in all)badge.Visible=true;});refresh();}));
                actions.Controls.Add(ActionButton("Hide all",()=>{Change(()=>{foreach(var badge in all)badge.Visible=false;});refresh();}));
                section.Controls.Add(actions);
                foreach(var a in entries.OrderByDescending(a=>profile.Preference(a,model).Pinned).ThenBy(a=>profile.Preference(a,model).Order)) {
                    int level=profile.Unlocked(a,model);
                    var pref=profile.Preference(a,model);
                    if(filter.SelectedIndex==1&&level==0||filter.SelectedIndex==2&&level>0||
                       filter.SelectedIndex==3&&(level==0||!pref.Visible||profile.Data.Hidden.Contains(a.Category)))continue;
                    Award award;
                    profile.Data.Awards.TryGetValue(profile.Key(a,model),out award);
                    var status=level==0?"Locked":a.Dynamic?"Current":"Level "+level;
                    var progress=a.Progress+" / "+a.Levels[Math.Min(a.Level,a.Levels.Length-1)];
                    var line=BadgeRow(a.Name+"  ·  "+status+"\n"+a.Category+" · "+progress+(award==null?"":" · "+award.Earned.ToString("yyyy-MM-dd")),a.Icon,a.Hint,level>0);
                    if(level>0) {
                        line.Controls.Add(ActionButton(pref.Visible?"Visible":"Hidden",()=>{Change(()=>pref.Visible=!pref.Visible);refresh();}));
                        line.Controls.Add(ActionButton(pref.Pinned?"Unpin":"Pin",()=>{Change(()=>pref.Pinned=!pref.Pinned);refresh();}));
                        line.Controls.Add(ActionButton("Up",()=>{Change(()=>MoveBadge(all,pref,-1));refresh();}));
                        line.Controls.Add(ActionButton("Down",()=>{Change(()=>MoveBadge(all,pref,1));refresh();}));
                    }
                    section.Controls.Add(line);
                }
            };
            refresh();
        },true);
        filter.SelectedIndexChanged+=(s,e)=>{lock(profile.Gate) if(refresh!=null)refresh();};
    }

    void StatsPage(FlowLayoutPanel page)
    {
        var all=profile.Stats("All");
        var top=profile.Top();
        page.Controls.Add(Caption("Current streak  "+all.Current+"d     Best  "+all.Record+"d     Active days  "+all.Days.Count,true));
        page.Controls.Add(Caption("Active time  "+Hours(all.Seconds)+"     Models  "+profile.Data.Models.Keys.Count(id=>profile.Stats(id).Seconds>0)));
        if(all.Days.Count>0)page.Controls.Add(Caption("First  "+all.First.ToString("yyyy-MM-dd")+"     Last  "+all.Last.ToString("yyyy-MM-dd")+"     Top model  "+(top==null?"—":profile.Data.Models[top])));
        var chart=new Panel {Width=475,Height=78,BackColor=Surface,Margin=new Padding(0,0,0,12),AccessibleName="Last 28 days of activity"};
        chart.Paint+=(s,e)=>{
            var values=Enumerable.Range(0,28).Select(i=>{long n;all.Days.TryGetValue(DateTime.Today.AddDays(i-27),out n);return n;}).ToArray();
            var max=Math.Max(1,values.Max());
            for(int i=0;i<values.Length;i++){
                int h=(int)(values[i]*55/max);
                using(var brush=new SolidBrush(h==0?Border:Muted))e.Graphics.FillRectangle(brush,8+i*16,66-Math.Max(2,h),10,Math.Max(2,h));
            }
        };
        page.Controls.Add(Caption("Last 28 days"));page.Controls.Add(chart);
        foreach(var app in new[]{"Codex","OpenCode"}) {
            var stat=profile.Stats(app);
            page.Controls.Add(Caption(app+"  ·  "+Hours(stat.Seconds)+"  ·  "+stat.Days.Count+" active days  ·  "+stat.Current+"d streak"));
        }
        foreach(var id in profile.Data.Models.Keys.OrderByDescending(id=>profile.Stats(id).Seconds)) {
            var stat=profile.Stats(id);
            page.Controls.Add(BadgeRow(profile.Data.Models[id]+"  ·  "+Hours(stat.Seconds)+"  ·  "+stat.Days.Count+"d","clock",
                "Current streak: "+stat.Current+"d\nBest streak: "+stat.Record+"d",true));
        }
        foreach(var a in profile.Collection(null).Where(a=>a.Category!="Model"&&a.Level<a.Levels.Length)
            .OrderByDescending(a=>(double)a.Progress/a.Levels[a.Level]).Take(3))
            page.Controls.Add(BadgeRow(a.Name+"  ·  "+a.Progress+"/"+a.Levels[a.Level],a.Icon,a.Hint,profile.Unlocked(a,null)>0));
    }
    static string Hours(long seconds) { return (seconds/3600.0).ToString("0.0",CultureInfo.InvariantCulture)+"h"; }

    void SettingsPage(FlowLayoutPanel page)
    {
        AddCheck(page,"Show Badge Descriptions",profile.Data.Descriptions,v=>profile.Data.Descriptions=v);
        AddCheck(page,"Automatically show new achievements",profile.Data.AutoShow,v=>profile.Data.AutoShow=v);
        AddCheck(page,"Achievement notifications",profile.Data.Notifications,v=>profile.Data.Notifications=v);
        AddCheck(page,Text("Start with Windows","Запускать вместе с Windows"),StartsWithWindows(),v=>{if(StartsWithWindows()!=v)SetStartup();});
        var lang=Choices(new[]{"English","Русский"});lang.SelectedIndex=useRussian?1:0;
        lang.SelectedIndexChanged+=(s,e)=>SetLanguage(lang.SelectedIndex==1?"ru":"en");
        page.Controls.Add(lang);page.Controls.Add(Caption("Visible categories",true));
        foreach(var category in Profile.Categories)AddCheck(page,category,!profile.Data.Hidden.Contains(category),v=>{
            if(v)profile.Data.Hidden.Remove(category);else if(!profile.Data.Hidden.Contains(category))profile.Data.Hidden.Add(category);
        });
    }
    void AddCheck(FlowLayoutPanel page,string label,bool value,Action<bool> apply)
    {
        var box=new CheckBox { Text=label,Checked=value,AutoSize=true,ForeColor=Ink,Margin=new Padding(0,4,0,8) };
        box.CheckedChanged+=(s,e)=>Change(()=>apply(box.Checked));page.Controls.Add(box);
    }
    void PreviewPage(FlowLayoutPanel page)
    {
        var block=Flow(true);block.AutoSize=true;block.Dock=DockStyle.None;block.AutoScroll=false;page.Controls.Add(block);
        Action draw=()=>{
            lock(profile.Gate){
                while(block.Controls.Count>0)block.Controls[0].Dispose();
                if(preview==null){block.Controls.Add(Caption("No activity"));return;}
                foreach(var key in new[]{"name","details","state"}){
                    object value;if(preview.TryGetValue(key,out value))block.Controls.Add(Caption(Convert.ToString(value),key=="name"));
                }
                foreach(var badge in previewBadges)block.Controls.Add(BadgeRow(badge.Name,badge.Icon,badge.Hint,true));
            }
        };
        draw();
        var refresh=new Timer { Interval=1250 };
        string last=null;
        refresh.Tick+=(s,e)=>{
            string current;
            lock(profile.Gate)current=Json.Serialize(preview)+Json.Serialize(previewBadges);
            if(current!=last){last=current;draw();}
        };
        block.Disposed+=(s,e)=>refresh.Dispose();refresh.Start();
    }
}
