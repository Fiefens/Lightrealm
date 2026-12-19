namespace Lightrealm
{
    public static class FreeScreens
    {
        // Background-framed (multiplayer, in a game)
        public static bool On => Multiplayer.Active && Multiplayer.Phase == "game" && Game1.GameWorld != null;

        public static bool Is(string st) => st == "imbuementmanage" || st == "partymanagement" || st == "charedit";

        public static string Under;

        public static Architect Owner;

        // the character the imbuement screen shows / changes
        public static Architect ImbueArchitect => On && Owner != null && Owner.IsAlive ? Owner : Game1.MostRecentPartyTurnArchitect;

        // A switch into a free screen is being carried out (from
        public static void Opening(string from)
        {
            if (!On)
            {
                Under = null;
                Owner = null;
                return;
            }
            Under = from == "otherturn" ? "otherturn" : "partyturn";
            var cur = Game1.MostRecentPartyTurnArchitect;
            Owner = cur != null && MultiplayerGame.IsMine(cur) ? cur : MultiplayerGame.OwnCharacter();
        }

        // A free screen is being closed to
        public static string Closing(string to)
        {
            string back = On && Under != null && to == "partyturn" ? Under : to;
            Under = null; Owner = null;
            return back;
        }
    }
}
