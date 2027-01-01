#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// In the headset a message waits behind a dialog (T-536). What the player did in the dialog may have settled it: "You need: gloves" is wrong once the gloves
    /// are on. A warning or the cause of an accident is outdated only if it is about exactly that, and what a step has done may carry a warning
    /// ("Keep treating the cabinet as live"), so a success stays until its station is over. The words are the rules' (<c>say</c> has no other mark); tests
    /// take them from the rules, so a changed text fails there. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public static class MessageAge
    {
        private const string InInventory = "press I", PutOn = "put the PPE on";

        /// <summary>Outdated, since the items <paramref name="changed"/> were taken or put down in the inventory?</summary>
        public static bool AfterInventory(Message message, RulesGame game, IReadOnlyCollection<string> changed)
        {
            if (changed.Count == 0 || Advises(message))
            {
                return false;
            }
            bool Names(string id) => Has(message, game.Items[id].Label);
            return message.Kind switch
            {
                "danger" => Has(message, PutOn) && changed.Any(Names) && !game.Items.Keys.Any(id => Names(id) && !game.Equipped.Contains(id)), // in the zone all of it is needed
                "warning" => Has(message, InInventory) && changed.Any(Names),
                _ => message.Kind == "info",
            };
        }

        /// <summary>Outdated, since the question that is <paramref name="kase"/>'s step <paramref name="step"/> is answered?</summary>
        public static bool AfterQuestion(Message message, Case kase, int step) => !Advises(message)
            && (message.Kind == "info" || (message.Kind == "warning" && kase.Steps.Take(step + 1).Any(s => Has(message, s.Text))));

        /// <summary>Outdated, since <paramref name="kase"/> is over?</summary>
        public static bool AfterStation(Message message, Case kase) =>
            AfterQuestion(message, kase, kase.Steps.Count) || message.Kind == "success" || (message.Kind == "warning" && Has(message, InInventory));

        // The restart after a burn repeats what to do when clothes burn.
        private static bool Advises(Message message) => Has(message, RulesGame.BurnAdvice);

        private static bool Has(Message message, string words) => message.Text.Contains(words, StringComparison.OrdinalIgnoreCase);
    }
}
