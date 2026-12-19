using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Section : Entity
    {
        public int Length { get; set; }

        public EntityList<Entity> Domains { get; set; } = new EntityList<Entity>();
        public Composition Parent;

        public List<string> Perspectives { get; set; } = new List<string>();
        public string Tone { get; set; }
        public int Quality { get; set; }
        public string Type { get; set; }
        public string Description { get; set; }

        public int Number { get; set; }

        public Section(string compositionType, Composition parent, int QualityMod, int number, string sectionType = "none")
        {
            this.Parent = parent;
            this.Number = number;
            this.Quality = Game1.GameWorld.rnd.Next(0, 8) + QualityMod;

            List<string> tones = new List<string>
            {
                "passionate", "depressed", "indignant", "joyful", "sombre", "optimistic", "angry",
                "serene", "excited", "pensive", "skeptical", "amused", "anxious", "hopeful"
            };

            List<string> perspectives = new List<string>
            {
                "admirable", "criticizing", "neutral", "nostalgic", "skeptical", "affectionate",
                "disdainful", "curious", "enthusiastic", "contemptuous"
            };

            this.Tone = tones[Game1.GameWorld.rnd.Next(tones.Count())];
            this.Perspectives = new List<string> { perspectives[Game1.GameWorld.rnd.Next(perspectives.Count())] };
            EntityList<Entity> generatedDomains = new EntityList<Entity>();
            if (Game1.GameWorld.rnd.NextDouble() < 0.8)
            {
                generatedDomains.Add(this.Parent.Subject);
            }
            double chanceToAddAdditionalDomain = 0.5;
            while (Game1.GameWorld.rnd.NextDouble() < chanceToAddAdditionalDomain)
            {
                Entity potentialDomain = Game1.GameWorld.Domains[Game1.GameWorld.rnd.Next(Game1.GameWorld.Domains.Count())];
                if (!generatedDomains.Contains(potentialDomain))
                {
                    generatedDomains.Add(potentialDomain);
                    chanceToAddAdditionalDomain *= 0.5;
                }
            }
            this.Domains = generatedDomains;

            this.Type = sectionType;

            if (compositionType == "song" && sectionType == "none")
            {
                this.Type = new List<string> { "verse", "chorus", "bridge" }[Game1.GameWorld.rnd.Next(3)];
            }
            else if (compositionType == "poem")
            {
                this.Length = Game1.GameWorld.rnd.Next(4, 10);
                this.Type = Loc.En("composition.stanza");
            }
            else if (compositionType == "book")
            {
                this.Length = Game1.GameWorld.rnd.Next(5, 50);
                this.Type = "Chapter";
            }

            List<string> formats = new List<string>
            {
                Loc.En("section.in_the_tone_is_evident_as", ("type", Type), ("number", Number), ("tone", Tone), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives))),
                Loc.En("section.delves_into_with_a_tone_offering", ("type", Type), ("number", Number), ("formatList", Game1.FormatList(Domains)), ("tone", Tone), ("formatAndList", Game1.FormatAndList(Perspectives))),
                Loc.En("section.with_a_tone_covers_and_reflects", ("tone", Tone), ("type", Type), ("number", Number), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives))),
                Loc.En("section.sets_a_mood_while_discussing_through", ("type", Type), ("number", Number), ("tone", Tone), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives))),
                Loc.En("section.the_tone_of_illuminates_viewed_from", ("tone", Tone), ("number", Number), ("type", Type), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives)))
            };
            string format = formats[Game1.GameWorld.rnd.Next(formats.Count())];
            Description = format;
        }

        public Section()
        {

        }

        public Section(string compositionType, Composition parent, int QualityMod, int number, string eventDescription = null, string sectionType = "none")
        {
            this.Parent = parent;
            this.Number = number;
            this.Quality = Game1.GameWorld.rnd.Next(0, 8) + QualityMod;

            List<string> tones = new List<string>
            {
                "passionate", "depressed", "indignant", "joyful", "sombre", "optimistic", "angry",
                "serene", "excited", "pensive", "skeptical", "amused", "anxious", "hopeful"
            };

            List<string> perspectives = new List<string>
            {
                "admirable", "criticizing", "neutral", "nostalgic", "skeptical", "affectionate",
                "disdainful", "curious", "enthusiastic", "contemptuous"
            };

            this.Tone = tones[Game1.GameWorld.rnd.Next(tones.Count())];
            this.Perspectives = new List<string> { perspectives[Game1.GameWorld.rnd.Next(perspectives.Count())] };
            this.Domains = new EntityList<Entity> { Parent.Subject };

            this.Type = sectionType;

            if (compositionType == "song" && sectionType == "none")
            {
                this.Type = new List<string> { "verse", "chorus", "bridge" }[Game1.GameWorld.rnd.Next(3)];
            }
            else if (compositionType == "poem")
            {
                this.Length = Game1.GameWorld.rnd.Next(4, 10);
                this.Type = Loc.En("composition.stanza");
            }
            else if (compositionType == "book")
            {
                this.Length = Game1.GameWorld.rnd.Next(5, 50);
                this.Type = "Chapter";
            }

            if (string.IsNullOrEmpty(eventDescription))
            {
                List<string> formats = new List<string>
                {
                    Loc.En("section.in_the_tone_is_evident_as", ("type", Type), ("number", Number), ("tone", Tone), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.delves_into_with_a_tone_offering", ("type", Type), ("number", Number), ("formatList", Game1.FormatList(Domains)), ("tone", Tone), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.with_a_tone_covers_and_reflects", ("tone", Tone), ("type", Type), ("number", Number), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.sets_a_mood_while_discussing_through", ("type", Type), ("number", Number), ("tone", Tone), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.the_tone_of_illuminates_viewed_from", ("tone", Tone), ("number", Number), ("type", Type), ("formatList", Game1.FormatList(Domains)), ("formatAndList", Game1.FormatAndList(Perspectives)))
                };
                string format = formats[Game1.GameWorld.rnd.Next(formats.Count())];
                Description = format;
            }
            else
            {
                List<string> formats = new List<string>
                {
                    Loc.En("section.in_the_tone_is_evident_as_2", ("type", Type), ("number", Number), ("tone", Tone), ("eventDescription", eventDescription), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.delves_into_when_with_a_tone", ("type", Type), ("number", Number), ("eventDescription", eventDescription), ("tone", Tone), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.with_a_tone_covers_when_and", ("tone", Tone), ("type", Type), ("number", Number), ("eventDescription", eventDescription), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.sets_a_mood_while_discussing_when", ("type", Type), ("number", Number), ("tone", Tone), ("eventDescription", eventDescription), ("formatAndList", Game1.FormatAndList(Perspectives))),
                    Loc.En("section.the_tone_of_illuminates_when_viewed", ("tone", Tone), ("type", Type), ("number", Number), ("eventDescription", eventDescription), ("formatAndList", Game1.FormatAndList(Perspectives)))
                };
                string format = formats[Game1.GameWorld.rnd.Next(formats.Count())];
                Description = format;
            }
        }
    }
}
