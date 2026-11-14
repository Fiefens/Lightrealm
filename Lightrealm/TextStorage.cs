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

        /// <summary>Written by this player's screen rather than by the game (e.g. "X left the block" noticed while drawing).
        /// Each player's log has its own; they're not part of the shared world (see DeterminismTest).</summary>
        public bool Local;

        public Quest AttachedQuest = null;

        public EntityList<Entity> Entities { get; set; } = new EntityList<Entity>();

        public TextStorage(string data, Color color, EntityList<Entity> Entities)
        {
            this.Data = data;
            this.Red = color.R;
            this.Green = color.G;
            this.Blue = color.B;
            this.Entities = Entities;
        }

        public TextStorage()
        {

        }

        
        public Color Color
        {
            // Every message colour is snapped onto the shared semantic palette (UITheme.MapTextColor),
            // so text reads consistently without touching the thousands of call sites. The stored RGB is unchanged.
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
