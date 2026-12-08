using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    public partial class Witchcraft2026Executor
    {
        // Semantic profiles from the selected MDPro4 script.zip, not card-name or
        // keyword guesses. Unknown effects remain unknown. This is not an engine.
        private const int SummonLimiter = 94977269;
        private const int SpellSummonLimiter = 19261966;
        private const int GraveFusionTrigger = 572850;

        internal sealed class WRestriction
        {
            public int Id, Player, Used, SummonLimit;
            public bool Active, SpellHandGrave;
            public bool MonsterSource = true;
            public bool NoSpecial, NoMonsterActivation, NoSpellActivation, SpellNegation, FieldMonsterNegation;
            public WRestriction Copy() { return (WRestriction)MemberwiseClone(); }
        }

        private readonly Dictionary<ClientCard, int> _limitCounts = new Dictionary<ClientCard, int>();
        private readonly Dictionary<ClientCard, int> _expires = new Dictionary<ClientCard, int>();
        private readonly HashSet<ClientCard> _summonLimitSources = new HashSet<ClientCard>();
        private readonly List<WPrediction> _predictions = new List<WPrediction>();
        private readonly HashSet<int> _graveFusionSpent = new HashSet<int>();

        private sealed class WPrediction
        {
            public WAction Action;
            public WState Before, After;
        }

        internal static bool IsSummon(WAction a)
        {
            return a.Kind == WKind.Recruit || a.Kind == WKind.DarkSummon || a.Kind == WKind.Gaze ||
                a.Kind == WKind.GenniLacrima || a.Kind == WKind.LacrimaRecruit || a.Kind == WKind.MaidExchange ||
                a.Kind == WKind.Recover || a.Kind == WKind.Fusion || a.Kind == WKind.RillieRecruit ||
                a.Kind == WKind.EdelRevive || a.Kind == WKind.MaidSummon || a.Kind == WKind.Unveiling;
        }

        internal static bool SummonsFromDeckOrExtra(WState s, WAction a)
        {
            switch (a.Kind)
            {
                case WKind.Recruit:
                case WKind.DarkSummon:
                case WKind.Gaze:
                case WKind.Fusion:
                case WKind.MaidExchange:
                    return true;
                case WKind.LacrimaRecruit:
                case WKind.GenniLacrima:
                    return RecruitOrigin(s, a) == WZone.Deck;
                case WKind.RillieRecruit:
                    // The entire simultaneous group generates at most one draw per tax.
                    return a.Recruits.Any(id => !s.Has(id, WZone.Hand));
                default:
                    return false;
            }
        }

        // Only reviewed persistent restrictions receive the hard-floodgate bonus.
        // The broad IsFloodgate list also contains ordinary reactive bosses.
        internal static bool HardFloodgate(int id)
        {
            switch (id)
            {
                case SummonLimiter: case SpellSummonLimiter:
                case 10963799: case 19740112: case 46145256: case 47961808:
                case 73356503: case 84478195: case 71564252: case 42009836:
                case 47084486: case 33746252: case 72634965: case 59509952:
                case 12435193: case 13974207: case 77585513: case 84636823:
                case 86099788: case 91279700: case 58481572: case 15397015:
                case 15291624: case 23931679: case 80611581: case 48626373:
                case 81674782: case 47355498: case 68462976: case 61740673:
                case 30241314: case 68937720: case 73599290: case 82732705:
                case 53334471: case 90846359: case 58921041: case 5851097:
                case 23516703: case 51452091: case 30459350:
                    return true;
                default: return false;
            }
        }

        internal static WZone RecruitOrigin(WState s, WAction a)
        {
            // A copied spell resolves as a monster effect. The same printed spell
            // activated directly has a different restriction profile.
            bool blockedHand = a.Kind == WKind.LacrimaRecruit &&
                s.Restrictions.Any(r => r.Active && r.SpellHandGrave);
            return !blockedHand && s.Has(a.Target, WZone.Hand) ? WZone.Hand : WZone.Deck;
        }

        internal static bool SummonAllowed(WState s, WAction a)
        {
            if (!IsSummon(a)) return true;
            if (s.Restrictions.Any(r => r.Active && r.NoSpecial)) return false;
            if (s.Restrictions.Any(r => r.Active && r.SummonLimit > 0 && r.Used >= r.SummonLimit)) return false;
            if (!s.Restrictions.Any(r => r.Active && r.SpellHandGrave)) return true;
            if (a.Kind == WKind.Unveiling && a.CopiedSpell == 0) return false;
            if (a.Kind == WKind.LacrimaRecruit) return s.Has(a.Target, WZone.Deck);
            // Fusion/Gaze summon FROM Extra; materials in hand/GY are not summon origins.
            // Recruit, Edel, Rillie, Genni, Terra and Maid are monster effects.
            return true;
        }

        internal static bool RestrictionAllowsEffect(WState s, WAction a)
        {
            if (a.Kind == WKind.Normal || a.Kind == WKind.SetTrap || a.Kind == WKind.DarkSummon) return true;
            bool monster = IsSpellcasterMaterial(a.Source) || a.Source == CardId.AshBlossom || a.Source == CardId.MaxxC;
            bool spell = IsModelSpell(a.Source);
            if (monster && s.Restrictions.Any(r => r.Active && r.NoMonsterActivation)) return false;
            if (spell && s.Restrictions.Any(r => r.Active && r.NoSpellActivation)) return false;
            if (spell && (a.Location == WZone.Hand || a.Location == WZone.Backrow) &&
                s.Restrictions.Any(r => r.Active && r.SpellNegation)) return false;
            if (monster && a.Location == WZone.Board && s.Restrictions.Any(r => r.Active && r.FieldMonsterNegation))
            {
                // These modeled effects Tribute their source as activation cost.
                // Skill Drain does not negate a monster absent at resolution.
                return a.Kind == WKind.Recruit || a.Kind == WKind.EdelRevive;
            }
            return true;
        }

        internal static string RestrictionSummary(WState s)
        {
            return string.Join(",", s.Restrictions.Select(r => r.Id + "/p" + r.Player +
                "/active=" + r.Active + "/used=" + r.Used + "/limit=" + r.SummonLimit +
                "/spell-hand-gy=" + r.SpellHandGrave + "/monster=" + r.MonsterSource +
                "/no-ss=" + r.NoSpecial + "/no-monster=" + r.NoMonsterActivation +
                "/no-spell=" + r.NoSpellActivation + "/spell-negated=" + r.SpellNegation +
                "/field-negated=" + r.FieldMonsterNegation));
        }

        private void ObserveOutcomes(WState s)
        {
            s.Turn = Duel.Turn;
            foreach (ClientCard card in Bot.GetMonsters().Concat(Enemy.GetMonsters())
                .Concat(Bot.GetSpells()).Concat(Enemy.GetSpells()).Where(c => c.IsFaceup()))
            {
                bool monster = card.Location == CardLocation.MonsterZone;
                bool persistentBackrow = card.Location == CardLocation.SpellZone &&
                    (card.HasType(CardType.Continuous) || card.HasType(CardType.Field) || card.HasType(CardType.Equip));
                if ((monster || persistentBackrow) && (card.Id == SummonLimiter || card.Id == SpellSummonLimiter ||
                    HardFloodgate(card.Id)))
                {
                    int used;
                    _limitCounts.TryGetValue(card, out used);
                    int id = card.Id;
                    s.Restrictions.Add(new WRestriction { Id = id, Player = card.Controller, MonsterSource = monster,
                        Active = !card.IsDisabled(), Used = used, SummonLimit = id == SummonLimiter ? 1 : 0,
                        SpellHandGrave = id == SpellSummonLimiter,
                        NoSpecial = id == 42009836 || id == 47084486 || id == 59509952 ||
                            id == 86099788 || id == 5851097 || (id == 72634965 && card.Controller == 1),
                        NoMonsterActivation = id == 33746252,
                        NoSpellActivation = id == 84636823,
                        SpellNegation = id == 84636823 || id == 61740673,
                        FieldMonsterNegation = id == 82732705 });
                }
                int expires;
                if (card.Controller == 0 && _expires.TryGetValue(card, out expires)) s.Temporary[card.Id] = expires;
            }
        }

        public override void OnSpSummoning()
        {
            // Capture existing limit sources before the summon completes. A newly
            // entering Winda does not retroactively count summons made before it.
            foreach (ClientCard card in Bot.GetMonsters().Concat(Enemy.GetMonsters()))
                if (card.Id == SummonLimiter && card.IsFaceup() && !Duel.SummoningCards.Contains(card))
                    _summonLimitSources.Add(card);
            base.OnSpSummoning();
        }

        public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
        {
            _freshBystreetShields.Remove(card);
            if ((currentPosition & (int)CardPosition.FaceDown) != 0) _opponent.ResetInstance(card);
            if ((currentPosition & (int)CardPosition.FaceDown) != 0)
            {
                _markaRevived.Remove(card);
                _limitCounts.Remove(card);
                _summonLimitSources.Remove(card);
                _expires.Remove(card);
            }
            Invalidate();
            base.OnPosChange(card, previousPosition, currentPosition);
        }

        private void SummonOutcomes()
        {
            if (Duel.LastSummonPlayer == 0)
            {
                foreach (ClientCard card in _summonLimitSources)
                {
                    int used; _limitCounts.TryGetValue(card, out used);
                    _limitCounts[card] = used + 1; // simultaneous group = one event
                }
                ChainInfo resolving = Duel.GetCurrentSolvingChainInfo();
                WAction action = PromptAction();
                if (resolving != null && resolving.ActivatePlayer == 0 &&
                    (resolving.ActivateId == CardId.Unveiling ||
                    (resolving.ActivateId == CardId.Genni && action != null && action.CopiedSpell == CardId.Unveiling)))
                    _unveilingProtection = true;
                if (resolving != null && resolving.ActivatePlayer == 0 && resolving.ActivateId == CardId.GazeOfTimaeus)
                    foreach (ClientCard card in Duel.LastSummonedCards.Where(c => c.Controller == 0))
                        _expires[card] = Duel.Turn + 1;
            }
            _summonLimitSources.Clear();
        }

        internal static WState ProjectDelayed(WState source, int endTurn)
        {
            WState result = source.Copy();
            foreach (var pair in source.Temporary.Where(p => p.Value <= endTurn))
                if (result.Has(pair.Key, WZone.Board)) result.Move(pair.Key, WZone.Board, WZone.Banished);
            return result;
        }

        // sourcePlayer and negation at the moment of resolution are essential:
        // Winda resists the opponent, not its controller, and Verre BELOW Vice has
        // not resolved yet. Do not feed a whole-chain endpoint into this predicate.
        internal static bool DestructionProtected(ClientCard card, int sourcePlayer, bool negated)
        {
            if (card == null || card.Location != CardLocation.MonsterZone || !card.IsFaceup() ||
                card.IsDisabled() || negated) return false;
            return card.Id == CardId.RedEyesDarkDragoon ||
                (card.Id == SummonLimiter && card.Controller != sourcePlayer);
        }

        private double FriendlyDestructionLoss(ClientCard card)
        {
            if (DestructionProtected(card, 0, false)) return 0;
            WState before = Observe();
            if (!before.Has(card.Id, Zone(card.Location))) return 3;
            WState after = before.Copy(); after.Move(card.Id, Zone(card.Location), WZone.Grave);
            // Bystreet's per-card prevention counter is not exposed by this client.
            // Do not assume that its once-per-turn shield remains unused.
            return Math.Max(0, WPlanner.Evaluate(before) - WPlanner.Evaluate(after));
        }

        internal double DestructionPairValue(ClientCard own, ClientCard enemy)
        {
            return RemovalValue(enemy, false) - FriendlyDestructionLoss(own);
        }

        private IList<ClientCard> SelectDestructionPair(IList<ClientCard> cards, int min, int max, bool cancelable)
        {
            // Lua SelectSubGroup can ask for one card at a time. Respect each actual
            // offered list; never substitute an absent enemy or two friendly cards.
            var pairs = (from own in cards where own.Controller == 0
                         from enemy in cards where enemy.Controller == 1
                         select new { Own = own, Enemy = enemy, Value = DestructionPairValue(own, enemy) })
                         .OrderByDescending(p => p.Value).ToList();
            if (pairs.Count > 0)
            {
                if (cancelable && pairs[0].Value <= 0) return new List<ClientCard>();
                return new[] { pairs[0].Own, pairs[0].Enemy }.Take(max).ToList();
            }
            return cards.OrderByDescending(c => c.Controller == 1 ? RemovalValue(c, false) : -FriendlyDestructionLoss(c))
                .Take(Math.Min(max, Math.Max(1, min))).ToList();
        }

        private void ReconcilePredictions()
        {
            if (_predictions.Count == 0) return;
            WState actual = Observe();
            foreach (WPrediction prediction in _predictions)
            {
                List<string> differences = new List<string>();
                foreach (long key in prediction.Before.Cards.Keys.Union(prediction.After.Cards.Keys).Union(actual.Cards.Keys))
                {
                    int id = (int)(key / 8); WZone zone = (WZone)(key % 8);
                    int expectedDelta = prediction.After.Count(id, zone) - prediction.Before.Count(id, zone);
                    int actualDelta = actual.Count(id, zone) - prediction.Before.Count(id, zone);
                    if (expectedDelta != actualDelta) differences.Add(id + "/" + zone + ":expectedDelta=" + expectedDelta + "/observedDelta=" + actualDelta);
                }
                bool restrictionsChanged = RestrictionSummary(prediction.After) != RestrictionSummary(actual);
                Logger.DebugWriteLine("Witchcraft2026 reconcile: " + prediction.Action +
                    " status=" + (differences.Count == 0 && !restrictionsChanged ? "matched" : "changed-or-interrupted") +
                    " differences=" + string.Join(";", differences) +
                    " expectedRestrictions=" + RestrictionSummary(prediction.After) +
                    " observedRestrictions=" + RestrictionSummary(actual) +
                    " expectedExpiry=" + string.Join(",", prediction.After.Temporary.Select(p => p.Key + "@" + p.Value)) +
                    " observedExpiry=" + string.Join(",", actual.Temporary.Select(p => p.Key + "@" + p.Value)) +
                    " expectedScore=" + WPlanner.Evaluate(prediction.After).ToString("0.0") +
                    " observedScore=" + WPlanner.Evaluate(actual).ToString("0.0") +
                    " modelActions=" + WPlanner.Actions(actual).Take(257).Count() +
                    " concurrent chain effects included; retire dependent forecast");
            }
            _predictions.Clear(); Invalidate();
        }
    }
}
