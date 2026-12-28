using System.Collections.Generic;

namespace Lbc.Meet
{
    /// <summary>The named people who come back, and the whole script.</summary>
    internal static partial class Lines
    {
        public static Dictionary<string, Tale> All() => Script.Read(Common, Floor, Money, People, House, Rare, Chat, Lines4.Talks);
        private static Regular R(string key, string name, string model, int seed, string top, string legs, string hair) => new Regular { Key = key, Name = name, Model = model, Seed = seed, Top = top, Legs = legs, Hair = hair };
        public static readonly Regular[] Regulars =
        {
            R("dolores", "Dolores", "person_woman2", 9101, "#6B3A78", "#2F2430", "#D9D6D0"), R("wendell", "Wendell", "person_man2", 9102, "#7A5B34", "#4A4038", "#6B5A48"), R("marvin", "Marvin", "person_man", 9103, "#17151A", "#17151A", "#15120F"), R("sunny", "Sunny Jim", "person_man", 9104, "#B08A3E", "#4A4038", "#7A2E17"),
            R("gil", "Gil", "person_man2", 9105, "#E9E6DF", "#1E1E24", "#4B2E1A"), R("oskar", "Oskar", "person_man", 9106, "#22524A", "#4A4038", "#B9B5AE"), R("bruno", "Bruno", "person_man2", 9107, "#A33B2B", "#2C3447", "#2A1B12"), R("archie", "Archie", "person_man", 9108, "#5A5F66", "#2B2B30", "#8A5A2B"),
            R("toby", "Toby", "person_man2", 9109, "#1F3E66", "#1E1E24", "#C79A4E"), R("elliot", "Elliot", "person_man", 9110, "#F4F1EA", "#1E1E24", "#4B2E1A"), R("finch", "Mr. Finch", "person_man2", 9111, "#2B2B30", "#1E1E24", "#8E8B86"), R("vale", "Mrs. Vale", "person_woman", 9112, "#15161B", "#15161B", "#8E8B86"),
            R("dex", "Dex", "person_woman2", 9113, "#6E7B52", "#4A4038", "#7A2E17"), R("quill", "Mr. Quill", "person_man", 9114, "#39586E", "#6D6453", "#15120F"), R("margot", "Margot", "person_woman", 9115, "#7C1D2D", "#15161B", "#15120F")
        };
    }
}
