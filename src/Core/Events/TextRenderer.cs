using System.Text;
using Praetoria.Core.Presentation;
using Praetoria.Core.State;

namespace Praetoria.Core.Events;

/// <summary>
/// Substitutes {role.field} tokens in authored prose against the live binding (BuildSpec §4
/// "role-variable substitution"). This is what turns one authored line into many lived ones:
/// {rival.name} becomes whoever the Binder chose. Supported fields: name, first (the given name), house, rank (the integer),
/// rankName (the ladder rung, e.g. "Lieutenant", when a career catalog is loaded), title (the house's rung by the era's name),
/// the pronouns he, him, his, hers and himself (she, her, her, hers and herself for a woman; He, Him, His, Hers and Himself open a
/// sentence), and rel, how the person stands to the player ("your son and heir"; Rel opens a sentence). {era:A|B} picks A in the
/// Republic and B under the Imperium. {years:counter} says the world counter as a span of years in words ("three years"), so a line that
/// counts never says a figure the rules do not hold. Unknown tokens are left intact (and reported by the content validator) rather than crashing a run.
/// </summary>
public static class TextRenderer
{
    /// <summary>The fields a token may name (docs/CONTENT_GUIDE.md, "Tokens"). The content validator reads this list.</summary>
    public static readonly IReadOnlySet<string> Fields = new HashSet<string>(StringComparer.Ordinal)
    {
        "name", "first", "house", "home", "grievance", "gratitude", "rank", "rankName", "service", "monarch", "title", "rel", "Rel", "who", "Who", "want",
        "he", "him", "his", "hers", "himself", "He", "Him", "His", "Hers", "Himself"
    };

    public static string Substitute(string template, EvalContext ctx)
    {
        if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0) return template;

        var sb = new StringBuilder(template.Length + 16);
        int i = 0;
        while (i < template.Length)
        {
            char ch = template[i];
            if (ch == '{')
            {
                int end = template.IndexOf('}', i + 1);
                if (end < 0) { sb.Append(template, i, template.Length - i); break; }
                string token = template.Substring(i + 1, end - i - 1);
                sb.Append(Resolve(token, ctx, original: template.Substring(i, end - i + 1)));
                i = end + 1;
            }
            else
            {
                sb.Append(ch);
                i++;
            }
        }
        return sb.ToString();
    }

    private static string Resolve(string token, EvalContext ctx, string original)
    {
        // {era:what the Republic says|what the Imperium says} — one authored line, two registers (docs/TITLES.md)
        if (token.StartsWith("era:", StringComparison.Ordinal))
        {
            var alt = token.Substring(4).Split('|', 2);
            return alt.Length == 2 ? (ctx.World.IsImperium ? alt[1] : alt[0]) : original;
        }
        // {terms:the custom|the short terms|the wide terms}: the emergency powers as the Senate granted them (the persona round, the political
        // player: the clerk read out the customary terms of powers granted on the short ones)
        if (token.StartsWith("terms:", StringComparison.Ordinal))
        {
            var alt = token.Substring(6).Split('|', 3); if (alt.Length != 3) return original;
            string t = ctx.World.Emergency?.Terms ?? "";
            return t == Systems.ConsulSystem.Narrow ? alt[1] : t == Systems.ConsulSystem.Wide ? alt[2] : alt[0];
        }
        // {years:counter}: a world counter as years in words, "three years" (persona playtest round 1, H-01: the Clerk's Book said "three
        // years" of an absence the Duties tab counted otherwise)
        if (token.StartsWith("years:", StringComparison.Ordinal))
        {
            string key = token.Substring(6); if (key.Length == 0) return original;
            int n = Math.Max(1, ctx.World.Counter(key)); return Counted.Word(n) + (n == 1 ? " year" : " years");
        }
        // {fact:key|words} or {fact:key@role|words}: what the report is about, by name, or the words where it is not to be had (B-19)
        if (token.StartsWith("fact:", StringComparison.Ordinal))
        {
            var alt = token.Substring(5).Split('|', 2); var keyRole = alt[0].Split('@', 2);
            string said = Presentation.Said.Of(ctx, keyRole[0], keyRole.Length == 2 ? keyRole[1] : "");
            return said.Length > 0 ? said : alt.Length == 2 ? alt[1] : original;
        }
        var parts = token.Split('.', 2);
        if (parts.Length != 2) return original;

        string role = parts[0];
        string field = parts[1];

        var c = ctx.Actor(role);
        if (c == null) return original;

        switch (field)
        {
            case "name": return c.Name;
            case "first": return First(c.Name);
            case "house":
                /* a spouse who has come to live in the player's house: "their family" is still the house they were born to */
                if (role == "spouse" && c.HouseId == ctx.World.Protagonist?.HouseId && c.BornHouseId.Length > 0 && c.BornHouseId != c.HouseId && ctx.World.Houses.TryGetValue(c.BornHouseId, out var born)) return born.Name;
                return ctx.World.Houses.TryGetValue(c.HouseId, out var h) ? h.Name : c.HouseId;
            case "home":
                /* the house a person comes from (docs/ALIVE_PLAN.md, item 1): one taken in or married into the player's house by the house
                   they were born to; anyone else by their own */
                if (ctx.World.Protagonist is { } me && c.HouseId == me.HouseId && c.BornHouseId.Length > 0 && c.BornHouseId != c.HouseId && ctx.World.Houses.TryGetValue(c.BornHouseId, out var from)) return from.Name;
                return ctx.World.Houses.TryGetValue(c.HouseId, out var own) ? own.Name : c.HouseId;
            case "grievance" or "gratitude":   /* what they hold most against the head, or to the head's credit, as said at the table (TableSystem) */
                return Systems.TableSystem.Why(ctx.World, c.Id, ctx.World.ProtagonistId, field == "grievance");
            case "rank": return c.CareerRank.ToString();
            case "rankName":
                return ctx.Content?.Careers.RankName(c.CareerTrack, c.CareerRank, ctx.World.Era) ?? c.CareerRank.ToString();
            case "service":    // the service the person is on the rolls of, by the era's name ("the Navy"); a service, where none is known (the persona loop, round 2, A-14)
                return ctx.Content?.Careers.ById(c.CareerTrack)?.NameIn(ctx.World.Era) ?? "a service";
            case "title":      // the house's rung by the era's name: "Prefect" in the Republic, "Baron" under the Imperium
                return ctx.World.Houses.TryGetValue(c.HouseId, out var th) ? ctx.Content?.Titles.NameOf(th.Title, ctx.World.Era) ?? th.Title : original;
            case "monarch": return Praetoria.Core.Pronoun.Monarch(c);   // "Emperor" or "Empress", by sex (round 2, F-03)
            case "rel": return Kinship.Said(ctx.World, c);
            case "want": return Systems.AmbitionSystem.Wants(c.Pursuit?.Goal is { Length: > 0 } goal ? goal : c.Ambition, c);   // what the person set out for, in words ("a command of her own")
            case "Rel": return Capital(Kinship.Said(ctx.World, c));
            case "who": return Who(ctx.World, c);
            case "Who": return Capital(Who(ctx.World, c));
            case "he" or "him" or "his" or "hers" or "himself":
                return Pronoun(c, field, ctx);
            case "He" or "Him" or "His" or "Hers" or "Himself":
                return Capital(Pronoun(c, field.ToLowerInvariant(), ctx));
            default: return original;
        }
    }

    /// <summary>A person as a sentence introduces them ({role.who}): one the player is tied to by their tie and given name ("your sister
    /// Rhea"), anyone else by name and house ("Rowena Thalen of House Thalen"). The persona playtest, round 2, M-10: a rival suitor who was
    /// the player's own sister was called "Rhea Corvan of House Corvan".</summary>
    public static string Who(World w, Character c)
    {
        string rel = Kinship.Said(w, c);
        if (rel == "you") return rel;
        if (rel != c.Name) return rel + " " + First(c.Name);
        return w.Houses.TryGetValue(c.HouseId, out var h) && !World.Outsider(h.Id) ? $"{c.Name} of {h.Name}" : c.Name;
    }

    /// <summary>The given name: the first word of the name ("Corvin" of "Corvin Castellan").</summary>
    public static string First(string name)
    {
        int space = name.IndexOf(' ');
        return space > 0 ? name[..space] : name;
    }

    /// <summary>The word for a person in the place of <paramref name="form"/> (he, him, his, hers, himself) by their sex. A person whose
    /// sex is not known is said by name where a pronoun would guess ("Corvin", "Corvin's"), so the verb after it still agrees.</summary>
    private static string Pronoun(Character c, string form, EvalContext ctx)
    {
        string sex = c.Sex is "male" or "female" ? c.Sex : ctx.Content?.Names.SexOf(First(c.Name)) ?? "";
        if (sex == "male") return form == "hers" ? "his" : form;
        if (sex == "female") return form switch { "he" => "she", "him" or "his" => "her", "hers" => "hers", _ => "herself" };
        return form switch { "he" or "him" => First(c.Name), "his" or "hers" => First(c.Name) + "'s", _ => "themself" };
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
