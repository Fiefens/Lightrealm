using Humanizer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Message : Entity
    {
        public Architect Sender;
        public Architect Receiver;

        public string MessageContent { get; set; } = "";
        public string MessageType { get; set; } = "";
        public string MessageID { get; set; } = "";

        public string PositiveResponse { get; set; } = "";
        public string DirectRefusalResponse { get; set; } = "";
        public string IgnorantResponse { get; set; } = "";
        public string DerailingResponse { get; set; } = "";
        public string FlatteringResponse { get; set; } = "";

        public bool IgnoreHeader = false;
        [System.Runtime.Serialization.OptionalField] public double SentCycle;

        public EntityList<Entity> ResponseEntitiesForOne = new EntityList<Entity>();
        public EntityList<Entity> ResponseEntitiesForTwo = new EntityList<Entity>();
        public EntityList<Entity> ResponseEntitiesForThree = new EntityList<Entity>();
        public EntityList<Entity> ResponseEntitiesForFour = new EntityList<Entity>();
        public EntityList<Entity> ResponseEntitiesForFive = new EntityList<Entity>();

        public EntityList<Location> StoredRevealLocations { get; set; } = new EntityList<Location>();
        public EntityList<Architect> StoredKnownArchs { get; set; } = new EntityList<Architect>();
        public EntityList<Entity> Subjects { get; set; } = new EntityList<Entity>();

        public LocString ContentText, PositiveText, RefusalText, IgnorantText, DerailingText, FlatteringText;

        public string ContentShown => Shown(ContentText, MessageContent);
        public string PositiveShown => Shown(PositiveText, PositiveResponse);
        public string RefusalShown => Shown(RefusalText, DirectRefusalResponse);
        public string IgnorantShown => Shown(IgnorantText, IgnorantResponse);
        public string DerailingShown => Shown(DerailingText, DerailingResponse);
        public string FlatteringShown => Shown(FlatteringText, FlatteringResponse);

        static string Shown(LocString text, string english) =>
            text == null || text.IsRaw ? Loc.Show(english) : Game1.Capitalize(text.Render());

        static string En(LocString s) => s == null ? null : s.English;

        public Message(Architect sender, Architect receiver, EntityList<Entity> subjects, string messageType, string messageID, LocString messageContent, LocString truthfulResponse, LocString madeUpResponse, LocString ignorantResponse, LocString derailingResponse, LocString flatteringResponse)
        {
            Sender = sender;
            MessageID = messageID;
            Receiver = receiver;
            Subjects = subjects;
            MessageType = messageType;
            ContentText = messageContent; PositiveText = truthfulResponse; RefusalText = madeUpResponse;
            IgnorantText = ignorantResponse; DerailingText = derailingResponse; FlatteringText = flatteringResponse;
            MessageContent = Game1.Capitalize(En(messageContent));
            PositiveResponse = Game1.Capitalize(En(truthfulResponse));
            DirectRefusalResponse = Game1.Capitalize(En(madeUpResponse));
            IgnorantResponse = Game1.Capitalize(En(ignorantResponse));
            DerailingResponse = Game1.Capitalize(En(derailingResponse));
            FlatteringResponse = Game1.Capitalize(En(flatteringResponse));

            // Set both sender and receiver as important if either is in the player's party
            if (Game1.GameWorld.GamePlayerAssociation != null)
            {
                var partyArchitects = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects;
                if (partyArchitects.Contains(Sender) || partyArchitects.Contains(Receiver))
                {
                    Sender.ImportantThisLoad = true;
                    Receiver.ImportantThisLoad = true;
                }
            }

            Game1.MessagesThisLoad.Add(this);
        }


        public Message()
        {

        }
    }
}
