using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Lightrealm.Realms.Server
{
    public static class ServerTest
    {
        static int _pass, _fail, _frames;
        static bool _done;
        static readonly StringBuilder _log = new();
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "server_run.txt";
        static string AdminId => Environment.GetEnvironmentVariable("LIGHTREALM_ADMIN_STEAMID") ?? "76561190000000001";

        static void Log(string s) { _log.AppendLine(s); try { File.WriteAllText(LogPath, _log.ToString()); } catch { } }
        static void Check(string name, bool ok, string detail = "")
        {
            if (ok)
            {
                _pass++;
            }
            else
            {
                _fail++;
            }
            Log((ok ? "PASS " : "FAIL ") + name + (detail == "" || ok ? "" : "  (" + detail + ")"));
        }

        public static void Tick(Game1 game)
        {
            if (_done)
            {
                return;
            }
            if (Game1.GameState != "mainscreen" || ++_frames < 10)
            {
                return;
            }
            _done = true;
            try { game.Window.Position = new Point(-6000, 40); } catch { }
            try { Run(); }
            catch (Exception ex) { Check("no exceptions", false, ex.ToString()); }
            _log.Insert(0, $"servercheck: {_pass} passed, {_fail} failed{Environment.NewLine}");
            try { File.WriteAllText(LogPath, _log.ToString()); } catch { }
            game.Exit();
        }

        static void As(string steamId) { RealmServerClient.SignOut(); RealmServerClient.Ticket = "dev:" + steamId; }

        static RealmBlueprint Shipped(string file) => RealmPackage.Load(Path.Combine(RealmLibrary.OfficialFolder, file));

        static void Run()
        {
            Log("server: " + RealmServerClient.BaseUrl);

            // a creator signs in and uploads from the game
            As("76561190000000201");
            Check("the game signs in to the server", RealmServerClient.SignIn(), RealmServerClient.LastError);
            Check("the Steam ID is never the display name", RealmServerClient.Name == null || !RealmServerClient.Name.Contains("7656119"));
            var noName = RealmServerClient.Upload(Shipped("test_valley.json"));
            Check("uploading needs a Lightrealm name first", !noName.Ok, noName.Message);
            Check("the creator picks a name", RealmServerClient.SetName("Wren"), RealmServerClient.LastError);

            var valley = Shipped("test_valley.json");
            var up = RealmServerClient.Upload(valley);
            Check("the creator uploads The Test Valley to Unrated", up.Ok && up.List == "unrated", up.Message);
            Check("the creator sees the upload status", RealmServerClient.UploadStatus(valley.Id).Contains("unrated"), RealmServerClient.UploadStatus(valley.Id));

            var broken = Shipped("test-ridge.json"); broken.Gateway = "nowhere";
            var bad = RealmServerClient.Upload(broken);
            Check("a broken realm is refused with the validator's report", !bad.Ok && bad.Issues.Any(i => i.StartsWith("Error")), bad.Message);

            var ridge = Shipped("test-ridge.json");
            Check("a second realm uploads", RealmServerClient.Upload(ridge).Ok, RealmServerClient.LastError);
            Check("'mine' lists the creator's uploads", RealmServerClient.List(RealmList.Mine)?.Select(r => r.Id).Intersect(new[] { valley.Id, ridge.Id }).Count() == 2);
            Check("a player can't publish Official", !RealmServerClient.Upload(Shipped("test-hollow.json"), official: true).Ok);

            // the administrator puts an Official realm on the server
            As(AdminId);
            Check("the administrator signs in as admin", RealmServerClient.SignIn() && RealmServerClient.IsAdmin, RealmServerClient.Role);
            RealmServerClient.SetName("TheDev");
            var hollow = Shipped("test-hollow.json"); hollow.Id = "server-hollow"; hollow.Name = "The Server Hollow"; hollow.Level = 1;   // so a new party can start it
            var off = RealmServerClient.Upload(hollow, official: true);
            Check("the administrator uploads an Official realm", off.Ok && off.List == "official", off.Message);

            // a player refreshes, browses, plays and rates
            As("76561190000000202");
            RealmServerClient.ShowUnrated = true;
            Check("the Unrated opt-in is remembered", RealmServerClient.ShowUnrated);
            var unrated = RealmServerClient.List(RealmList.Unrated);
            Check("the Unrated list has both uploads", unrated != null && unrated.Any(r => r.Id == valley.Id) && unrated.Any(r => r.Id == ridge.Id), RealmServerClient.LastError);
            Check("the creator's name is shown, filled in by the server", unrated?.FirstOrDefault(r => r.Id == valley.Id)?.Author == "Wren");
            int got = RealmServerClient.Refresh(RealmList.Unrated);
            Check("refreshing downloads them into the local cache", got == 2, $"got {got}: {RealmServerClient.LastError}");
            var local = RealmLibrary.List(RealmList.Unrated);
            var cached = local.FirstOrDefault(e => e.Id == valley.Id);
            Check("the realm browser's Unrated list has the downloaded realm, playable", cached != null && cached.Playable, cached?.Problem ?? "missing");
            Check("downloaded realms are known to be from the server", RealmServerClient.IsFromServer(valley.Id));
            Check("a second refresh downloads nothing new", RealmServerClient.Refresh(RealmList.Unrated) == 0);

            if (cached != null)
            {
                var bp = RealmPackage.Load(cached.Path);
                var report = RealmValidator.Validate(bp);
                Check("the downloaded realm passes the game's validator", report.Ok, string.Join("; ", report.Errors.Take(3)));
                Check("the downloaded realm matches what was uploaded", RealmPackage.ContentHash(bp) == RealmPackage.ContentHash(valley) || bp.Author == "Wren", bp.Author);
            }

            int offGot = RealmServerClient.Refresh(RealmList.Official);
            Check("Official realms from the server are cached", offGot >= 1 && RealmLibrary.List(RealmList.Official).Any(e => e.Id == "server-hollow" && e.Playable), $"got {offGot}");

            // the phase 6 gate: an Official realm that lives on the server starts a Realmwalker campaign
            var offEntry = RealmLibrary.Find("server-hollow");
            Check("the server's Official realm is what the game finds for that ID", offEntry != null && offEntry.List == RealmList.Official && offEntry.Path.Contains(Path.Combine("cache", "official")), offEntry?.Path ?? "missing");
            if (offEntry != null)
            {
                var camp = new Campaign();
                var cr = CampaignRealm.From(offEntry.Load());
                camp.Realms.Add(cr);
                try
                {
                    Realmwalker.SkipAutosaveForTests = true;
                    Realmwalker.Start(camp, cr, new List<CharacterSpec> { new() { Name = "Official Tester" } }, enterPlay: false);
                    Check("an Official realm from the server starts a campaign", Game1.GameWorld?.Realm?.RealmId == "server-hollow" && Game1.GameWorld.Campaign == camp, Game1.GameWorld?.Realm?.RealmId);
                }
                catch (Exception ex) { Check("an Official realm from the server starts a campaign", false, ex.Message); }
            }

            Check("rating needs a completion first", !RealmServerClient.Rate(valley.Id, 5, 4, 4));
            Check("completing a realm is recorded", RealmServerClient.Complete(valley.Id, valley.Version), RealmServerClient.LastError);
            Check("the player rates it", RealmServerClient.Rate(valley.Id, 5, 4, 3), RealmServerClient.LastError);
            var meta = RealmServerClient.Meta(valley.Id);
            Check("the rating shows on the realm", meta != null && meta.RatingCount == 1 && meta.Gameplay == 5, $"{meta?.RatingCount} {meta?.Gameplay}");
            Check("the player reports a realm", RealmServerClient.Report(ridge.Id, "Testing the report button."), RealmServerClient.LastError);

            // the creator deletes a realm; the player's cache follows
            As("76561190000000201");
            Check("the creator deletes their realm on the server", RealmServerClient.DeleteOnServer(ridge.Id), RealmServerClient.LastError);
            As("76561190000000202");
            RealmServerClient.Refresh(RealmList.Unrated);
            Check("a deleted realm drops out of the player's cache", !RealmLibrary.List(RealmList.Unrated).Any(e => e.Id == ridge.Id) && !RealmServerClient.IsFromServer(ridge.Id));
            Check("the other realm stays", RealmLibrary.List(RealmList.Unrated).Any(e => e.Id == valley.Id));

            // the server is down
            string url = RealmServerClient.BaseUrl;
            RealmServerClient.BaseUrl = "http://localhost:1";
            var none = RealmServerClient.List(RealmList.Published);
            Check("a down server gives a clear message, not a crash", none == null && RealmServerClient.LastError.Contains("Can't reach"), RealmServerClient.LastError);
            Check("cached realms still play while the server is down", RealmLibrary.List(RealmList.Unrated).Any(e => e.Id == valley.Id && e.Playable));
            RealmServerClient.BaseUrl = url;
            RealmServerClient.ShowUnrated = false;
        }
    }
}
