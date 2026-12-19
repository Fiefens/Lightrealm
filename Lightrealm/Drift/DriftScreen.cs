using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class DriftScreen
    {
        static World W => Game1.GameWorld;
        static DriftState D => W?.Drift;
        static string First(Architect a) => a?.Name?.Split(' ')[0] ?? "boss";

        // none, board, job
        public static string Mode = "none";
        static DriftJob _job;
        static bool _reminder;
        static int _byId;
        static Architect By => Entity.EntityGetOrNull<Architect>(_byId) ?? W?.GamePlayerAssociation?.ActiveParty?.Architects.FirstOrDefault(a => a.IsAlive);
        static bool _prevDown;
        static float _age;
        static Point _m;
        public static bool Open => Mode != "none" && W != null && (D != null || Tutorial.Active);
        static Architect Giver => Tutorial.Active ? Tutorial.Head : D?.Giver;
        // the jobs on the board (the tutorial's one job)
        static List<DriftJob> BoardJobs => Tutorial.Active ? new List<DriftJob> { Tutorial.Job } : D.Board;

        static readonly Rectangle Box = new Rectangle(480, 260, 1600, 900);
        static Rectangle Row(int i) => new Rectangle(Box.X + 80, Box.Y + 200 + i * 110, Box.Width - 160, 90);
        static Rectangle Choice(int i, int n) => new Rectangle(Box.X + 80, Box.Bottom - 80 - (n - i) * 100, Box.Width - 160, 84);

        public static void OpenBoard(Architect by = null)
        {
            if (by != null)
            {
                _byId = by.ID;
            }
            Mode = "board";
            _job = null;
            _age = 0;
            _prevDown = true;
        }
        public static void OpenJob(DriftJob j, bool reminder, Architect by = null)
        {
            if (by != null)
            {
                _byId = by.ID;
            }
            if (j == null)
            {
                OpenBoard();
                return;
            }
            Mode = "job";
            _job = j;
            _reminder = reminder;
            _age = 0;
            _prevDown = true;
        }
        public static void Close() { Mode = "none"; _job = null; }

        // the choices under a job at its current level: (id, label)
        public static List<(string Id, string Label)> Choices(DriftJob j, bool reminder)
        {
            var g = First(Giver);
            var list = new List<(string, string)>();
            if (reminder)
            {
                list.Add(("ok", Loc.T("drift.dialog.on_it")));
                if (j.Asked == 0)
                {
                    list.Add(("more", Loc.T("drift.dialog.what")));
                }
                else if (j.Asked == 1)
                {
                    list.Add(("more", Loc.T("drift.dialog.huh")));
                }
                else
                {
                    list.Add(("sorry", Loc.T("drift.dialog.sorry")));
                }
                return list;
            }
            switch (j.Asked)
            {
                case 0:
                    list.Add(("take", Loc.T("drift.dialog.take_0", ("giver", g))));
                    list.Add(("more", Loc.T("drift.dialog.what")));
                    list.Add(("back", Loc.T("drift.dialog.what_else")));
                    break;
                case 1:
                    list.Add(("take", Loc.T("drift.dialog.take_1", ("giver", g))));
                    list.Add(("more", Loc.T("drift.dialog.huh")));
                    break;
                default:
                    list.Add(("take", Loc.T("drift.dialog.take_2", ("giver", g))));
                    list.Add(("sorry", Loc.T("drift.dialog.sorry")));
                    break;
            }
            return list;
        }

        public static void Choose(string id)
        {
            if (_job == null)
            {
                return;
            }
            var j = _job; var by = By;
            if (Tutorial.Active)
            {
                // the tutorial's job: the same dialog, nothing filed in the world (Tutorial/Tutorial.cs)
                switch (id)
                {
                    case "take": case "sorry": Close(); Tutorial.JobTaken(); break;
                    case "more": j.Asked = Math.Min(2, j.Asked + 1); _age = 0; break;
                    case "back": OpenBoard(); break;
                    case "ok": Close(); break;
                }
                return;
            }
            switch (id)
            {
                case "take": Close(); DriftDirector.Do(by, "take", j); break;   // (a job gone stale reopens the board)
                case "more": DriftDirector.Do(by, "more", j); _age = 0; break;
                case "back": OpenBoard(); break;
                case "ok": Close(); break;
                case "sorry": Close(); DriftDirector.Do(by, "sorry", j); break;
            }
        }

        public static void Pick(DriftJob j)
        {
            if (j == null)
            {
                return;
            }
            OpenJob(j, false);
            if (!Tutorial.Active)
            {
                DriftDirector.Do(By, "pick", j); // the map is marked to where it starts
            }
        }

        public static bool Update(Point m, List<Keys> newly, float dt)
        {
            if (!Open)
            {
                if (Mode != "none")
                {
                    Mode = "none";
                }
                return false;
            }
            _m = m;
            _age += dt;
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown && _age > 0.25f; _prevDown = down;
            if (newly.Contains(Keys.Escape))
            {
                newly.Remove(Keys.Escape);
                Close();
                return true;
            }
            var board = BoardJobs;
            if (Mode == "board")
            {
                for (int i = 0; i < board.Count && i < 4; i++)
                    if (newly.Contains(Keys.D1 + i) || (click && Row(i).Contains(m)))
                    {
                        Pick(board[i]);
                        return true;
                    }
                if (click && Choice(0, 1).Contains(m))
                {
                    Close();
                }
                return true;
            }
            var ch = Choices(_job, _reminder);
            for (int i = 0; i < ch.Count; i++)
                if (newly.Contains(Keys.D1 + i) || (click && Choice(i, ch.Count).Contains(m)))
                {
                    Choose(ch[i].Id);
                    break;
                }
            return true;
        }

        public static void Draw(SpriteBatch sb)
        {
            if (!Open)
            {
                return;
            }
            var d = D; var g = Giver; var board = BoardJobs;
            var font = UITheme.Small;
            var mouse = _m;
            sb.Draw(UITheme.Pixel, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.5f);
            UITheme.Panel(sb, Box, Loc.T("drift.board.title", ("faction", Tutorial.Active ? Tutorial.Camp?.Location?.Name : d.Faction?.Name), ("giver", g?.Name)), true, UITheme.Event, new Color(10, 8, 16, 245));
            if (Mode == "board")
            {
                string head = DriftDirector.Says(g, Loc.S(board.Count == 0 ? "drift.board.nothing" : "drift.board.pick_one")).Render();
                sb.DrawString(font, Loc.Show(head), new Vector2(Box.X + 80, Box.Y + 110), UITheme.Social);
                for (int i = 0; i < board.Count && i < 4; i++)
                {
                    var r = Row(i); bool hov = r.Contains(mouse);
                    UITheme.ButtonFrame(sb, r, hov);
                    sb.DrawString(font, Loc.Show($"[{i + 1}]  {board[i].Title}"), new Vector2(r.X + 24, r.Y + 28), hov ? UITheme.Accent : UITheme.Text);
                }
                var c = Choice(0, 1); bool ch = c.Contains(mouse);
                UITheme.ButtonFrame(sb, c, ch);
                sb.DrawString(font, Loc.T("drift.board.not_now"), new Vector2(c.X + 24, c.Y + 26), ch ? UITheme.Accent : UITheme.TextMuted);
                return;
            }
            // the job: only the leader's words, everything asked so far, newest brightest (playtest 12-09)
            float y = Box.Y + 110;
            for (int i = 0; i <= _job.Asked && i < 3; i++)
            {
                foreach (var line in UITheme.Wrap(font, DriftDirector.Says(g, _job.Lines[i]).Render(), Box.Width - 160))
                {
                    sb.DrawString(font, Loc.Show(line), new Vector2(Box.X + 80, y), i == _job.Asked ? UITheme.Social : UITheme.TextMuted);
                    y += 34;
                }
                y += 16;
            }
            var choices = Choices(_job, _reminder);
            for (int i = 0; i < choices.Count; i++)
            {
                var r = Choice(i, choices.Count); bool hov = r.Contains(mouse);
                UITheme.ButtonFrame(sb, r, hov);
                sb.DrawString(font, Loc.Show($"[{i + 1}]  {choices[i].Label}"), new Vector2(r.X + 24, r.Y + 26), hov ? (choices[i].Id == "sorry" ? UITheme.Danger : UITheme.Accent) : UITheme.Text);
            }
        }

        // before the game: the roles

        static Rectangle RoleCard(int i) => new Rectangle(330 + i * 660, 470, 580, 560);
        public static readonly Button RoleBack = new Button("Back", 1080, 1150, 400, new List<string>() { "driftrole" });

        public static DriftSetup.Role UpdateRoles(Point m, List<Keys> newly)
        {
            _m = m;
            bool down = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            bool click = down && !_prevDown; _prevDown = down;
            if (DriftSetup.Chosen == null)
            {
                return null;
            }
            for (int i = 0; i < DriftSetup.Offered.Count; i++)
                if (newly.Contains(Keys.D1 + i) || (click && RoleCard(i).Contains(m)))
                {
                    return DriftSetup.Offered[i];
                }
            return null;
        }

        public static void DrawRoles(SpriteBatch sb)
        {
            var font = UITheme.Small; var big = UITheme.Large;
            var mouse = _m;
            var f = DriftSetup.Chosen;
            if (f == null)
            {
                if (DriftSetup.Problem == null)
                {
                    Game1.DrawCenteredText(sb, Loc.T("drift.roles.finding"), 200, big, Color.White);
                    return;
                } // (multiplayer: the host's pick is on its way)
                Game1.DrawCenteredText(sb, Loc.T("drift.roles.nobody"), 200, big, Color.White);
                float yy = 500;
                foreach (var l in UITheme.Wrap(font, DriftSetup.Problem ?? "", 1600)) { Game1.DrawCenteredText(sb, l, (int)yy, font, UITheme.Notice); yy += 36; }
                return;
            }
            Game1.DrawCenteredText(sb, Loc.T(Multiplayer.Active ? "drift.roles.title_party" : "drift.roles.title", ("faction", f.Name)), 200, big, Color.White);
            Game1.DrawCenteredText(sb, Loc.T("drift.roles.question"), 330, font, UITheme.TextMuted);
            for (int i = 0; i < DriftSetup.Offered.Count; i++)
            {
                var r = RoleCard(i); var role = DriftSetup.Offered[i]; bool hov = r.Contains(mouse);
                UITheme.Panel(sb, r, null, false, hov ? UITheme.Accent : UITheme.EdgeDim, new Color(14, 12, 22, 240));
                sb.DrawString(big, Loc.T("drift.role." + role.Id + ".name"), new Vector2(r.X + 40, r.Y + 40), hov ? UITheme.Accent : UITheme.Text);
                float y = r.Y + 140;
                foreach (var l in UITheme.Wrap(font, Loc.T("drift.role." + role.Id + ".blurb"), r.Width - 80)) { sb.DrawString(font, Loc.Show(l), new Vector2(r.X + 40, y), UITheme.Text); y += 34; }
                y += 30;
                // stats: the top three in green (+), the middle one in gray, the bottom three in red (-)
                string[] names = { "STR", "DEX", "AGL", "CHA", "FOC", "CRE", "END" };
                float x = r.X + 40;
                foreach (var (v, k) in role.Stats.Select((v, k) => (v, k)).OrderByDescending(t => t.v))
                {
                    string tok = (v >= 5 ? "+" : v <= 3 ? "-" : "") + Loc.Show(names[k]);
                    var col = v >= 5 ? UITheme.Success : v <= 3 ? UITheme.Danger : UITheme.TextMuted;
                    float w = font.MeasureString(Loc.Show(tok + " ")).X;
                    if (x + w > r.Right - 40)
                    {
                        x = r.X + 40;
                        y += 36;
                    }
                    sb.DrawString(font, Loc.Show(tok), new Vector2(x, y), col);
                    x += w + 6;
                }
                sb.DrawString(font, Loc.Show($"[{i + 1}]"), new Vector2(r.X + 40, r.Bottom - 70), UITheme.TextMuted);
            }
        }
    }
}
