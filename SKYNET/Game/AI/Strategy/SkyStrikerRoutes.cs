using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace Skynet.Game.AI.Strategy
{
    // Search runs in isolated native games. A live client only looks up a
    // continuation among the offers it just received, with V9 as the fallback.
    internal sealed partial class SkyStrikerLab
    {
        private const string RouteFormat = "sky-route-v1";
        private const int Engage = 63166095, Zero = 76072561, Kagari = 63288573;
        private const int Hayate = 8491308, Roze = 37351133, Vision = 20508881;
        private const int Hornet = 52340444, Anchor = 98338152, Fallen = 30271097;
        private const int Rota = 32807846, Lemn = 34433770;
        private readonly Dictionary<string, int> _forks = new Dictionary<string, int>();
        private string _history, _last, _opening;
        private int _steps;
        private bool Routes { get { return _mode.StartsWith("route", StringComparison.Ordinal) ||
            _model != null && _model.Format == RouteFormat; } }
        private bool Recording { get { return Routes && _mode != ""; } }
        private bool InRoute
        {
            get
            {
                return Routes && _duel.Player == 0 && _duel.Turn == 2 && _steps < 96 &&
                    _duel.Phase >= DuelPhase.Main1 && _duel.Phase < DuelPhase.Main2;
            }
        }

        private void StartRoute()
        {
            _steps = 0;
            _last = "Start";
            _history = RouteFormat;
            _opening = null;
            _forks.Clear();
            foreach (string fork in _mode.Split('-').Skip(1))
            {
                string[] parts = fork.Split('.');
                _forks.Add(parts[0], int.Parse(parts[1]));
            }
        }

        private void Event(string name)
        {
            if (!InRoute) return;
            _history = Digest(_history + "|" + name);
            _last = name;
            if (Recording) Logger.WriteLine("SKYROUTE_EVENT " + name);
        }

        internal void ObserveAttack()
        {
            if (InRoute && Bot.BattlingMonster != null)
                Event("Attack." + Bot.BattlingMonster.Id + (Enemy.BattlingMonster == null ? ".direct" : ".monster"));
        }

        private string Starter()
        {
            return Bot.HasInHand(Raye) ? (Bot.HasInHand(Linkage) ? "Both" : "Raye") :
                Bot.HasInHand(Linkage) ? "Linkage" : Bot.HasInHand(Engage) ? "Engage" :
                Bot.HasInHand(Rota) ? "Rota" : "Dig";
        }

        private int PickRoute(IList<string> keys)
        {
            if (!InRoute || keys.Count == 0) return 0;
            ++_steps;
            if (_opening == null) _opening = Starter();
            string phase = _duel.Phase == DuelPhase.Main1 ? "Main" : "Battle";
            string bodies = string.Join(".", Bot.GetMonsters().Select(c =>
                c.Id.ToString() + (c.Attacked ? "x" : "o")).OrderBy(s => s, StringComparer.Ordinal));
            string context = phase + "." + _opening + "." + Starter() + "." + Context() + "." +
                (Enemy.LifePoints <= 1500 ? "finish" : "press") + "." + bodies + "." + _last;
            // PublicKey masks opposing sets. Own known resources and resolved
            // events prevent a fork from applying across a different prefix.
            string state = Digest(PublicKey() + "|" + context + "|" + _history + "|" +
                string.Join(",", Bot.Graveyard.Select(c => c.Id).OrderBy(i => i)) + "|" +
                string.Join(",", Bot.Banished.Select(c => c.Id).OrderBy(i => i)) + "|" +
                string.Join(",", Bot.ExtraDeck.Select(c => c.Id).OrderBy(i => i)) + "|" +
                string.Join(",", Enemy.Graveyard.Select(c => c.Id).OrderBy(i => i)) + "|" +
                string.Join(",", keys));
            int pick = 0;
            if (_model != null && keys.Count > 1)
            {
                int best = 0;
                for (int i = 1; i < keys.Count; ++i)
                {
                    int value;
                    if (!_model.Weights.TryGetValue("x" + Digest(state + "|" + keys[i]), out value))
                        _model.Weights.TryGetValue("g" + Digest(context + "|" + keys[0] + "|" + keys[i]), out value);
                    if (value > best)
                    {
                        pick = i;
                        best = value;
                    }
                }
            }
            else if (_forks.Count > 0)
            {
                int index;
                if (_forks.TryGetValue(state.Substring(0, 24), out index) && index < keys.Count)
                    pick = index;
            }
            if (Recording)
                Logger.WriteLine("SKYROUTE_STEP " + state + " " + context + " " + pick + " " +
                    string.Join(",", keys) + " " + Snapshot());
            _history = Digest(_history + "|" + state + "|" + keys[pick]);
            _last = keys[pick];
            return pick;
        }

        private int RouteAction(IList<LegalAction> actions, IList<double> scores, int chosen)
        {
            if (!InRoute) return chosen;
            string first = ActionKey(actions[chosen]);
            if (first == null) return chosen;
            var keys = new List<string> { first };
            var slots = new List<int> { chosen };
            if (_duel.CurrentChain.Count == 0 && scores[chosen] >= 10)
            {
                foreach (int i in Enumerable.Range(0, actions.Count).OrderByDescending(i => scores[i]))
                {
                    if (scores[i] < 10 || keys.Count >= 16) break;
                    string key = ActionKey(actions[i]);
                    if (key == null || keys.Contains(key)) continue;
                    keys.Add(key);
                    slots.Add(i);
                }
            }
            return slots[PickRoute(keys)];
        }

        internal IList<ClientCard> RouteTarget(IList<ClientCard> cards, IList<ClientCard> chosen, int hint)
        {
            if (!InRoute || chosen.Count != 1 || !cards.Contains(chosen[0])) return chosen;
            var source = _duel.GetCurrentSolvingChainInfo() ??
                (_duel.GetCurrentChainCard() == null ? null : _duel.CurrentChainInfo.LastOrDefault());
            if (source == null || source.ActivatePlayer != 0) return chosen;
            int id = source.ActivateId;
            Func<ClientCard, bool> allowed;
            string kind;
            if (hint == HintMsg.AddToHand && (id == Engage || id == Zero || id == Kagari || id == Rota))
            {
                kind = "Find";
                allowed = c => c.Controller == 0 && c.IsCode(Raye, Roze, Engage, Linkage, Hornet, Anchor, Lemn);
            }
            else if (hint == HintMsg.SpSummon && (id == Raye || id == Linkage))
            {
                kind = "Deploy";
                allowed = c => c.Controller == 0 && c.IsCode(Kagari, Zero, Hayate, 90673288);
            }
            else if (id == Vision && cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand))
            {
                kind = "Discard";
                allowed = c => c.IsCode(Lemn, 51227866, Vision, 98829635, 38817295, Anchor, Hornet);
            }
            else if (id == Linkage && hint == HintMsg.ToGrave)
            {
                kind = "Pay";
                allowed = c => c.Controller == 0 && c.Location == CardLocation.SpellZone &&
                    c.IsFacedown() && !c.IsCode(Linkage, Engage);
            }
            else if (hint == HintMsg.Destroy && (id == Zero || id == Fallen))
            {
                kind = "Clear";
                allowed = c => c.Controller == 1 && c.IsFaceup() && c.Id > 0;
            }
            else return chosen;

            var options = new List<ClientCard> { chosen[0] };
            if (allowed(chosen[0]))
                foreach (var card in cards.Where(allowed).OrderBy(c => c.Id))
                    if (options.Count < 16 && !options.Any(c => c.Id == card.Id)) options.Add(card);
            var keys = options.Select(c => kind + "." + id + "." +
                (c.Controller == 1 && !c.IsFaceup() ? "set" : c.Id.ToString())).ToList();
            int index = PickRoute(keys);
            return index == 0 ? chosen : new List<ClientCard> { options[index] };
        }
    }
}
