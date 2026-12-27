using Praetoria.Core.Commands;
using Praetoria.Core.Data;
using Praetoria.Core.State;
using Praetoria.Core.Systems;

namespace Praetoria.Core.Presentation;

/// <summary>One thing the head may do to or for a person, as the menu on their portrait offers it: its label, what it does, why it
/// cannot be done now (or null), the existing command, and how it is asked first. <see cref="Group"/>: "kind" (a visit, a gift, a loan,
/// the physicians, a post, a match) or "harsh" (a slight, striking from the line, casting out, an accident). <see cref="Ask"/>: "" (done
/// at once), "plain" (asked with <see cref="AskBody"/>), "treaty" (a marriage by treaty) or "accident". <see cref="Go"/>: where the act
/// is finished instead, when it needs more than one press (a match for one of the house is chosen under Dynasty, Marriages).</summary>
public sealed record PersonAct(string Id, string Label, string Group, string Tip, string? Refusal, ICommand? Command, string Cost = "", string Ask = "", string AskTitle = "", string AskBody = "", string AskYes = "", string Go = "");

/// <summary>Acts on a person in one place (docs/QOL_PLAYTEST.md, item 17: "visit and slight are on the profile, the gift in Houses, the
/// physician on You, and harsh acts on the tree"). Each act is the command those windows already use, with the refusal it gives; the
/// sums are the smallest each window offers, and the window that offers more is named in the tooltip.</summary>
public static class PersonActs
{
    public const int PurseSum = 5;

    public static List<PersonAct> Of(World w, ContentDatabase content, CommandContext ctx, DealingsSystem? dealings, string personId)
    {
        var list = new List<PersonAct>(); var me = w.Protagonist; var them = w.Char(personId);
        if (me is not { Alive: true } || them is not { Alive: true } || them.Id == me.Id || Nation.IsHouse(them.HouseId) || World.Outsider(them.HouseId)) return list;   // a khan beyond the rim is no one to visit or slight
        var mine = w.House(me.HouseId); var theirs = w.House(them.HouseId); if (mine == null || theirs == null) return list;
        string pid = me.Id, him = Pronoun.Him(them); bool ours = them.HouseId == mine.Id, grown = them.Age >= DynastySystem.AgeOfMajority;
        int regard = Opinion.Of(w, them.Id, me.Id);

        // a visit, or amends
        // a visit is worth less each time it is paid again soon, and half to one who hates you (RegardDeeds.VisitWorth): the figure is on the button
        var visit = new SeekAllyCommand(pid, them.Id); int worth = RegardDeeds.VisitWorth(w, pid, them.Id); string visitWhy = RegardDeeds.VisitWhy(w, pid, them.Id); bool atHome = SeekAllyCommand.Free(w, pid, them.Id);
        list.Add(new PersonAct("visit", $"{(regard < 0 ? "Make amends" : "Pay a visit")}: +{worth}", "kind",
            $"{them.Name} thinks {worth} the better of you, and you of {him}{(visitWhy.Length > 0 ? ": " + visitWhy : "")}. Each visit within {Counted.Years(RegardDeeds.VisitSpan)} of the last is worth less ({string.Join(", ", RegardDeeds.VisitWorths.Select(v => "+" + v))}), and the whole again after {Counted.Years(RegardDeeds.VisitSpan)} with none.{(atHome ? " The first visit of the year to one of your own house asks no influence." : "")}",
            visit.CanExecute(ctx) ? null : "needs 1 influence", visit, atHome ? "" : "1 influence"));
        // an evening: one a year, free, with one of your own, a friend or a rival (Evenings; the price trend of 2026-12-24)
        var evening = new AskEveningCommand(pid, them.Id);
        if (evening.Refusal(ctx) is not "" and var spent)
            list.Insert(0, new PersonAct("evening", "Spend an evening together", "kind", $"An evening with {them.Name}, as a scene: {Pronoun.He(them)} has something to say, you choose what to say back, and {Pronoun.He(them)} will bring it up again. One a year, and it costs nothing.", spent, evening, "", Go: "evening"));
        // a bout in the drill hall, with one of the house or a friend (DuelCalls)
        if (grown && (ours || regard >= 20) && DuelCalls.BoutRefusal(w, me, them) is var boutNo)
            list.Add(new PersonAct("bout", "Train together", "kind", $"A bout in the drill hall: blunted blades, first to {Counted.Word(DuelSystem.Touches)} touches, and you fight it yourself. {them.Name} thinks {DuelCalls.BoutRegard} the better of you, and your strain falls by {DuelCalls.BoutStrain}, whoever wins. Every {Counted.Word(DuelCalls.BoutsAStep)} bouts make you a little better with a blade, up to {Counted.Word(DuelCalls.BoutSteps * DuelCalls.BoutsAStep)} of them. One a year.", boutNo, null, "", Go: "bout:" + them.Id));
        if (ours)
        {
            var gift = new WealthCommand(pid, WealthCommand.Gift, them.Id, PurseSum.ToString());
            list.Add(new PersonAct("gift", $"Give {Money.Show(PurseSum)}", "kind", $"{Money.Credits(PurseSum)} of your own to {them.Name}, who thinks the better of you for it. Other sums are under House, in Purses and the will.", gift.Refusal(ctx), gift, "of your own"));
            if (them.OwesHead == 0)
            {
                var lend = new WealthCommand(pid, WealthCommand.Lend, them.Id, PurseSum.ToString());
                list.Add(new PersonAct("loan", $"Lend {Money.Show(PurseSum)}", "kind", $"{Money.Credits(PurseSum)} of your own, lent to {them.Name} without interest. Other sums, and a loan at interest, are under House, in Purses and the will.", lend.Refusal(ctx), lend, "of your own"));
            }
            var send = new LifeCommand(pid, LifeCommand.Send, them.Id);
            list.Add(new PersonAct("physician", "Send your physicians", "kind", $"{Pronoun.HisCap(them)} health +6, and an illness cured; {Money.Credits(LifeSystem.PhysicianCredits)} from your own purse. {Pronoun.HeCap(them)} will remember who sent them.", send.Refusal(ctx), send, Money.Show(LifeSystem.PhysicianCredits)));
            if (grown)
            {
                // a post of the household: those they may take, the one they would do best first (House, the council)
                var posts = HouseholdSystem.Roles.Where(r => mine.Duty(r)?.HolderId != them.Id).Select(r => (r, no: HouseholdSystem.AssignRefusal(w, me, r, them))).ToList();
                foreach (var (role, _) in posts.Where(x => x.no == null).OrderByDescending(x => HouseholdSystem.Fit(them, x.r)).ThenBy(x => x.r, StringComparer.Ordinal).Take(2))
                {
                    var holder = mine.Duty(role) is { } d ? w.Char(d.HolderId) : null;
                    list.Add(new PersonAct("post:" + role, $"Make {him} {HouseholdSystem.RoleName(role).ToLowerInvariant()}", "kind", $"The {HouseholdSystem.RoleName(role).ToLowerInvariant()}'s work, paid {Money.Credits(HouseholdSystem.PostPay(mine))} a year{(holder != null ? $"; {holder.Name} gives it up" : "")}. The posts and their reserves are under House, the council.", null, new DelegateCommand(pid, role, them.Id)));
                }
                if (posts.Count > 0 && posts.All(x => x.no != null)) list.Add(new PersonAct("post", "A post of the household", "kind", "The posts are under House, the council.", posts[0].no, null));
            }
            if (!ProposeMarriageCommand.IsMarried(w, them.Id) && !CourtshipSystem.Promised(w, them.Id) && them.Age >= DynastySystem.AgeOfMajority - 4)
                list.Add(new PersonAct("match", $"Find {him} a match", "kind", $"The families who would have {him}, with what each brings, are under Dynasty, Marriages.", null, null, Go: "dynasty:marriages"));
        }
        else
        {
            bool head = Economy.HeadOf(w, theirs)?.Id == them.Id;
            if (head && dealings != null)
            {
                int giftSum = DealingsSystem.GiftSizes[1], loanSum = DealingsSystem.LoanSizes[0], rate = DealingsSystem.LoanRates[0];
                var gift = new DealingsCommand(pid, DealingsCommand.Gift, theirs.Id, dealings, giftSum.ToString());
                list.Add(new PersonAct("gift", $"Send a gift of {Money.Show(giftSum)}", "kind", dealings.GiftSays(w, theirs, giftSum) + " Other sums are under Houses.", gift.Refusal(ctx), gift, "from the treasury"));
                var lend = new DealingsCommand(pid, DealingsCommand.Lend, theirs.Id, dealings, loanSum.ToString(), rate);
                list.Add(new PersonAct("loan", $"Lend {Money.Show(loanSum)} at {rate} in 100", "kind", dealings.LendSays(w, theirs, loanSum, rate) + " Other sums and rates are under Houses.", lend.Refusal(ctx), lend, "from the treasury"));
            }
            if (grown && !ProposeMarriageCommand.IsMarried(w, them.Id) && them.Sex != "")
            {
                // a match by treaty with one of the house, yourself first (the Houses window's own choice)
                var suitors = w.LivingCharacters().Where(c => c.HouseId == mine.Id && c.Age >= DynastySystem.AgeOfMajority && c.Sex != "" && c.Sex != them.Sex && !ProposeMarriageCommand.IsMarried(w, c.Id))
                    .OrderByDescending(c => c.Id == pid).ThenBy(c => c.Id, StringComparer.Ordinal).Take(2).ToList();
                foreach (var s in suitors)
                {
                    var pm = new ProposeMarriageCommand(pid, s.Id, them.Id, content.Titles); string who = s.Id == pid ? "yourself" : s.Name;
                    list.Add(new PersonAct("match:" + s.Id, s.Id == pid ? "Propose yourself" : $"Propose {s.Name}", "kind", $"Marry {who} to {them.Name} by treaty, on custom's terms. To offer other terms, arrange the match under Dynasty, Marriages.", pm.Refusal(ctx), pm, "2 influence",
                        Ask: "treaty", AskBody: $"Propose {who} ⚭ {them.Name} by treaty"));
                }
            }
        }

        // the harsh acts
        var slight = new NeedleRivalCommand(pid, them.Id);
        int slightCost = RegardDeeds.NeedleCost(w, pid, them.Id);
        string slightSays = $"{them.Name} thinks {NeedleRivalCommand.TheyThink} the worse of you, and you {(slightCost > 0 ? $"{slightCost} the worse of {him}" : $"no worse of {him} than you do, having slighted {him} {Counted.Times(RegardDeeds.RecentNeedles(w, pid, them.Id))} lately")}. What you did is written under the reason on both sides, with its year.";
        list.Add(new PersonAct("slight", $"Slight {him}", "harsh", slightSays, slight.CanExecute(ctx) ? null : "needs 1 influence", slight, "1 influence",
            Ask: "plain", AskTitle: $"Slight {them.Name}?", AskBody: slightSays + " It costs 1 influence.", AskYes: $"Slight {him}"));
        // a duel that a war hangs on (DuelCalls): offered to end one, or where one could come of it and there is no love between the two
        if (!ours && grown && Economy.HeadOf(w, theirs)?.Id == them.Id && (w.AtWar(mine.Id, theirs.Id) || regard <= DuelCalls.GloveAt && DuelCalls.CanMarch(w, theirs)))
        {
            var glove = new GloveCommand(pid, them.Id); bool war = w.AtWar(mine.Id, theirs.Id); int odds = FeudSystem.DuelOdds(me, them);
            string says = $"You fight it yourself, blow by blow, on open ground between your two ships. {DuelCalls.Spare(w, "war:" + them.Id).Replace("There is no war. ", "")} That is if you win, and let {him} live. Kill {him}, and {(war ? "the war goes on, and is fought harder" : $"{theirs.Name} goes to war with you")}. {DuelCalls.WarLose(w, them)} A hand like yours beats one like {Pronoun.His(them)} {SchemeSystem.In100(odds)}.";
            list.Add(new PersonAct("glove", war ? "Offer to end the war, blade to blade" : $"Call {him} out before the Senate", "harsh", says, glove.Refusal(ctx), glove, "", Ask: "plain", AskTitle: war ? $"End the war with {them.Name}, one against one?" : $"Call {them.Name} out, with a war on it?", AskBody: says, AskYes: war ? "Send the herald" : "Throw down the glove"));
        }
        if (ours && grown)
        {
            bool struck = DisownSystem.IsStruck(them);
            var strike = new DisownCommand(pid, struck ? DisownCommand.Restore : DisownCommand.Strike, them.Id);
            string strikeSays = struck ? DisownSystem.RestoreSays(w, them) : DisownSystem.StrikeSays(w, them);
            list.Add(new PersonAct(struck ? "restore" : "strike", struck ? "Restore to the line" : "Strike from the line", "harsh", strikeSays, strike.Refusal(ctx), strike,
                Ask: "plain", AskTitle: (struck ? "Restore " : "Strike ") + them.Name + (struck ? " to the line?" : " from the line?"), AskBody: strikeSays, AskYes: struck ? $"Restore {him}" : $"Strike {him} out"));
            var cast = new DisownCommand(pid, DisownCommand.CastOut, them.Id);
            list.Add(new PersonAct("cast_out", "Cast out", "harsh", DisownSystem.CastOutSays(w, them), cast.Refusal(ctx), cast,
                Ask: "plain", AskTitle: "Cast " + them.Name + " out of the house?", AskBody: DisownSystem.CastOutSays(w, them), AskYes: $"Cast {him} out"));
        }
        else if (!ours && DisownSystem.Standing(w, them, DisownSystem.CastOut)?.HouseId == mine.Id)
        {
            var back = new DisownCommand(pid, DisownCommand.TakeBack, them.Id);
            list.Add(new PersonAct("take_back", "Take back into the house", "kind", DisownSystem.TakeBackSays(w, them), back.Refusal(ctx), back,
                Ask: "plain", AskTitle: "Take " + them.Name + " back into the house?", AskBody: DisownSystem.TakeBackSays(w, them), AskYes: $"Take {him} back"));
        }
        if (!ours && grown)
        {
            var knife = new AssassinateCommand(pid, them.Id, content.Friction);
            list.Add(new PersonAct("accident", "Arrange an accident", "harsh", $"Two agents: {AssassinateCommand.OddsSays(w, me, them)}. Traced to you, it is a blood feud with {theirs.Name}, and the Senate hears of it.",
                knife.CanExecute(ctx) ? null : "unreachable, or no agents", knife, "2 agents", Ask: "accident", AskBody: $"Arrange an accident for {them.Name}"));
        }
        return list;
    }
}
