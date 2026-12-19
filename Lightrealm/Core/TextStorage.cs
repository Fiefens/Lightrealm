using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class TextStorage
    {
        public string Data { get; set; }

        private byte red;
        private byte green;
        private byte blue;


        public bool Visible = false;

        public bool Local;

        [NonSerialized, Newtonsoft.Json.JsonIgnore, JsonIgnore] public bool Unseen;
        [NonSerialized, Newtonsoft.Json.JsonIgnore, JsonIgnore] public bool BlindHidden;

        public Quest AttachedQuest = null;

        public EntityList<Entity> Entities { get; set; } = new EntityList<Entity>();

        public LocString Text;
        public string OtherActor;
        public bool Capitalized;
        [NonSerialized, Newtonsoft.Json.JsonIgnore, JsonIgnore] string _shown;
        [NonSerialized, Newtonsoft.Json.JsonIgnore, JsonIgnore] int _shownVersion = -1;

        [Newtonsoft.Json.JsonIgnore, JsonIgnore]
        public string Display
        {
            get
            {
                if (Text == null || Text.IsRaw || Loc.IsEnglish && OtherActor != null)
                {
                    return Loc.Show(Data);
                }
                if (_shownVersion == Loc.Version && _shown != null)
                {
                    return _shown;
                }
                string s = OtherActor != null ? Loc.RenderOther(Text, OtherActor) : Text.Render();
                if (Capitalized)
                {
                    s = Loc.Cap(s);
                }
                _shown = s; _shownVersion = Loc.Version;
                return s;
            }
        }

        public TextStorage(LocString data, Color color, EntityList<Entity> Entities) : this(data, color, Entities, false) { }

        public TextStorage(LocString data, Color color, EntityList<Entity> Entities, bool capitalize)
        {
            Text = data;
            Capitalized = capitalize;
            string en = data == null ? null : data.English;
            if (capitalize && en != null)
            {
                en = Game1.Capitalize(en);
            }
            // multiplayer
            this.Data = Game1.OtherPlayersYou(en);
            if (en != null && this.Data != en)
            {
                OtherActor = Game1.ObservationActor?.Name.Split(' ')[0];
            }
            this.Red = color.R;
            this.Green = color.G;
            this.Blue = color.B;
            this.Entities = Entities;
            this.Unseen = LogSight.Unseen(Entities);
        }

        public TextStorage()
        {

        }

        
        public Color Color
        {
            // every message colour is snapped onto the shared semantic palette
            get => UITheme.MapTextColor(new Color(red, green, blue));
            set
            {
                red = value.R;
                green = value.G;
                blue = value.B;
            }
        }

        public byte Red
        {
            get => red;
            set => red = value;
        }

        public byte Green
        {
            get => green;
            set => green = value;
        }

        public byte Blue
        {
            get => blue;
            set => blue = value;
        }
    }
}
