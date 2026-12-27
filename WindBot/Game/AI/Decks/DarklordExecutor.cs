using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Darklord", "AI_Darklord")]
    public class DarklordExecutor : RouteExecutor
    {
        private const int Djehuty = 10426067;
        private const int Gulgolet = 84031359;
        private const int Token = 84031360;
        private const int Kambi = 12500059;
        private const int Nightshade = 86825114;
        private const int Colchica = 298846;
        private const int Indulged = 82773292;
        private const int Ixchel = 52840267;
        private const int Nasten = 25339070;
        private const int Morningstar = 25451652;
        private const int Superbia = 11260714;
        private const int Ukoback = 92807548;
        private const int Contact = 14517422;
        private const int Banishment = 87112784;
        private const int Dance = 99941223;
        private const int Sanctified = 48152161;
        private const int Rebellion = 50501121;
        private const int Eveningstar = 10136446;
        private const int First = 4167084;
        private const int Herald = 46935289;
        private const int Condemned = 35306215;

        // A paid cost or attempted summon can matter even if the corresponding effect is stopped.
        private bool normalSpent;
        private bool djehutyUsed;
        private bool banishmentUsed;
        private bool tokensUsed;
        private int fusionChoice;
        private bool morningstarSummon;

        public DarklordExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            // Herald's other trigger retrieves Ritual cards, which are absent from this build.
            AddExecutor(ExecutorType.Activate, Herald, () => Ready() && Respond() &&
                Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.Activate, Sanctified, () => Ready() && Respond() &&
                MonsterEffect(Duel.CurrentChainInfo.LastOrDefault()) && HasTrapCost());
            AddExecutor(ExecutorType.Activate, First, FirstEffect);
            AddExecutor(ExecutorType.Activate, Morningstar, () => Ready() &&
                (ActivateDescription == Util.GetStringId(Morningstar, 1)
                    ? Bot.Deck.Count > Bot.GetMonsterCount() + Enemy.GetMonsterCount() + 2
                    : Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Effect))));
            AddExecutor(ExecutorType.Activate, Eveningstar, EveningstarEffect);
            AddExecutor(ExecutorType.Activate, Rebellion, () => Ready() && HasTrapCost() && EnemyBoard() &&
                (Respond() || Enemy.BattlingMonster != null || Duel.Player == 0 && Duel.CurrentChain.Count == 0));

            AddExecutor(ExecutorType.Activate, Djehuty, () => Ready() && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.Activate, Gulgolet, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, Indulged, () => Ready() && DefaultCheckWhetherBotCanSearch() &&
                Live(Nasten) && (Bot.HasInDeck(Gulgolet) || Bot.HasInDeck(Ixchel)));
            AddExecutor(ExecutorType.Activate, Ukoback, Ready);
            AddExecutor(ExecutorType.Activate, Superbia, Ready);
            AddExecutor(ExecutorType.Activate, Nightshade, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.Activate, Colchica, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.Activate, Condemned, () => Ready() &&
                (Duel.Phase == DuelPhase.End || Bot.Hand.Any(c => DiscardCost(c) < 8)));
            AddExecutor(ExecutorType.Activate, Ixchel, () => Card.Location == CardLocation.MonsterZone && CopyEffect());
            AddExecutor(ExecutorType.Activate, Nasten, () => Card.Location == CardLocation.MonsterZone && CopyEffect());

            AddExecutor(ExecutorType.Summon, Djehuty);
            AddExecutor(ExecutorType.SpSummon, Herald, HeraldLink);
            AddExecutor(ExecutorType.SpSummon, Condemned, CondemnedLink);
            AddExecutor(ExecutorType.Activate, Dance, () => Ready() && !Field(Eveningstar) && CanFuse());
            AddExecutor(ExecutorType.Activate, Banishment, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Kambi, KambiEffect);
            AddExecutor(ExecutorType.SpSummon, Colchica, () => Field(Nightshade) && !Field(Colchica));
            AddExecutor(ExecutorType.Activate, Ixchel, DrawPair);
            AddExecutor(ExecutorType.Activate, Djehuty, RecoverCard);
            AddExecutor(ExecutorType.Activate, Contact, () => Ready() && CanRevive());
            AddExecutor(ExecutorType.Summon, Morningstar, TributeMorningstar);
            AddExecutor(ExecutorType.Summon, Ukoback);
            AddExecutor(ExecutorType.Summon, Indulged, () => Hand(Dance) || Hand(Ixchel) || Field(Condemned));
            AddExecutor(ExecutorType.Activate, Nasten, SummonNasten);
            AddExecutor(ExecutorType.Activate, Dance, () => Ready() && CanFuse() && WantFirst());
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            normalSpent = djehutyUsed = banishmentUsed = tokensUsed = morningstarSummon = false;
            fusionChoice = 0;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            fusionChoice = 0;
        }

        public override void OnSummoning()
        {
            base.OnSummoning();
            morningstarSummon = false;
            if (Duel.LastSummonPlayer == 0)
                normalSpent = true;
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player != 0 || card == null)
                return;
            if (card.IsCode(Banishment))
                banishmentUsed = true;
            if (card.Location == CardLocation.MonsterZone)
            {
                if (card.IsCode(Djehuty))
                    djehutyUsed = true;
                if (card.IsCode(Gulgolet))
                    tokensUsed = true;
            }
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            morningstarSummon = false;
        }

        // If the normal summon remains after an interrupted Kambi line, Condemned can
        // supply the two Tributes from the GY. Otherwise only spend surplus bodies.
        private bool TributeMorningstar()
        {
            if (normalSpent || !Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Effect)) ||
                (Grave(Dance) && Field(Eveningstar)))
                return false;
            bool alternative = Bot.HasInMonstersZone(Condemned, notDisabled: true, faceUp: true) &&
                Bot.Graveyard.Count(c => c.Data != null && c.Data.HasType(CardType.Monster)) >= 2 &&
                !resolvedEffectIdList.Contains(_CardId.ArtifactLancea);
            if (!alternative && Bot.GetFaceupMonsters().Count(c => c.IsCode(Token, Djehuty, Ukoback, Gulgolet)) < 2)
                return false;
            morningstarSummon = true;
            return true;
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (morningstarSummon)
            {
                List<ClientCard> offered = cards.Where(c => c.Controller == 0).Distinct()
                    .OrderBy(c => c.IsCode(Token, Gulgolet) ? 0 : c.IsCode(Eveningstar, First, Herald) ? 2 : 1)
                    .ThenBy(c => c.Attack).ToList();
                return AI.FindTributeSelection(offered, min, max);
            }
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            if (morningstarSummon && Duel.CurrentChain.Count == 0 && hint == HintMsg.Remove &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave))
                return cards.Distinct().OrderBy(c => c.IsCode(Kambi, Colchica, Nightshade) ? 0 :
                    c.IsCode(Gulgolet, Djehuty, Superbia) ? 2 : 1).Take(min).ToList();
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool KambiEffect()
        {
            if (!Ready() || !Bot.HasInDeck(Nightshade) || Field(Condemned) || Field(Eveningstar))
                return false;
            if (Card.Location == CardLocation.Hand)
                return !Hand(Djehuty) && Bot.Hand.Count >= 2 && !Field(Kambi);
            if (Card.Level != 1)
                return false;
            AI.SelectNumber(1); // Tribute only Kambi. Nightshade is the level 1 target.
            return true;
        }

        private bool Link(int first, int second)
        {
            List<ClientCard> monsters = Bot.GetFaceupMonsters();
            ClientCard a = monsters.FirstOrDefault(c => c.IsCode(first));
            ClientCard b = monsters.FirstOrDefault(c => c.IsCode(second));
            if (a == null || b == null || !a.HasRace(CardRace.Fairy) || !b.HasRace(CardRace.Fairy))
                return false;
            if (Card.IsCode(Herald) && a.Attribute != b.Attribute)
                return false;
            AI.SelectMaterials(new List<ClientCard> { a, b });
            return true;
        }

        private bool HeraldLink()
        {
            if (Field(Herald))
                return false;
            return Link(Djehuty, Gulgolet) || Link(Condemned, Indulged) || Link(Ukoback, Gulgolet);
        }

        private bool CondemnedLink()
        {
            if (Field(Condemned) || Field(Eveningstar) || Bot.Hand.Count == 0)
                return false;
            return Link(Colchica, Nightshade) || Link(Djehuty, Indulged) ||
                Link(Djehuty, Gulgolet) || Link(Djehuty, Ukoback);
        }

        private static bool DarklordCard(ClientCard c)
        {
            return c.HasSetcode(0xef);
        }

        private bool HasTrapCost()
        {
            return Bot.Hand.Any(c => DarklordCard(c) && c.Data != null && c.Data.HasType(CardType.Monster)) ||
                Bot.GetFaceupMonsters().Any(c => DarklordCard(c) && !c.IsCode(Eveningstar, First, Token));
        }

        private int DiscardCost(ClientCard c)
        {
            if (c.IsCode(Gulgolet))
                return 0;
            if (c.IsCode(Morningstar, Superbia))
                return 1;
            if (Bot.Hand.Count(h => h.Id == c.Id) > 1 || c.IsCode(Nightshade, Kambi))
                return 2;
            if (c.IsCode(Djehuty) && !normalSpent || c.IsCode(Dance) && !Field(Eveningstar) ||
                c.IsCode(Banishment) && !banishmentUsed)
                return 9;
            if (c.IsCode(Contact) && Grave(Djehuty) && Field(Condemned))
                return 2;
            return c.IsCode(Sanctified, Rebellion, Nasten, Indulged) ? 3 : 5;
        }

        private bool DrawPair()
        {
            return Card.Location == CardLocation.Hand && Ready() && DefaultCheckWhetherBotCanDraw() &&
                Bot.Deck.Count > 2 && Bot.Hand.Any(c => c != Card && DarklordCard(c) && DiscardCost(c) < 8);
        }

        private bool SummonNasten()
        {
            return Card.Location == CardLocation.Hand && Ready() && !Field(Eveningstar) &&
                Bot.Hand.Count(c => c != Card && DarklordCard(c) && DiscardCost(c) < 8) >= 2 &&
                (Hand(Gulgolet) || Hand(Contact) || Hand(Dance) || Grave(Dance) || Grave(Banishment));
        }

        private bool RecoverCard()
        {
            // Keep Dance in the GY for the opposing turn. Recovery from the GY works under Droll.
            return Ready() && Card.Location == CardLocation.Grave &&
                Bot.Graveyard.Any(c => c != Card && c.IsCode(Gulgolet, Contact, Ixchel, Sanctified,
                    Rebellion, Banishment, Nasten, Indulged));
        }

        private static bool MonsterEffect(ChainInfo link)
        {
            return link != null && link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.MonsterZone &&
                link.RelatedCard != null && link.RelatedCard.Controller == 1 &&
                link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.IsFaceup() &&
                !link.RelatedCard.IsDisabled();
        }

        private bool FirstEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(First, 0) ||
                ActivateDescription <= 0 && (AI.SelectingEffectYn || Duel.LastSummonedCards.Contains(Card)))
                return EnemyBoard();
            return Bot.LifePoints > 1000 && Duel.CurrentChain.Count == 0 &&
                (CanRevive() || Hand(Djehuty) || Hand(Gulgolet) || Hand(Ixchel));
        }

        private bool EveningstarEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(Eveningstar, 0) ||
                ActivateDescription <= 0 && (AI.SelectingEffectYn || Duel.LastSummonedCards.Contains(Card)))
                return true;
            return CopyEffect();
        }

        private bool CanRevive()
        {
            return Grave(Ixchel) || Grave(Nasten) || Grave(Superbia) || Grave(Eveningstar) || Grave(First) ||
                Grave(Djehuty) && !djehutyUsed || Grave(Gulgolet) && !tokensUsed ||
                Grave(Indulged) && Field(Condemned) && !Field(Herald);
        }

        private bool CanFuse()
        {
            if (resolvedEffectIdList.Contains(_CardId.ArtifactLancea) ||
                Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true) ||
                Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true))
                return false;

            // Count public face-up enemy Darklords only. Exclude our established bosses when
            // evaluating whether a copied Dance is worth its LP and a once-per-turn effect.
            List<ClientCard> fairies = Bot.Hand.Concat(Bot.Graveyard).Concat(Bot.GetFaceupMonsters())
                .Concat(Enemy.GetFaceupMonsters().Where(DarklordCard))
                .Where(c => !c.IsCode(Eveningstar, First) && DarklordCard(c) && c.Data != null &&
                    c.Data.HasType(CardType.Monster)).ToList();
            return Bot.HasInExtra(Eveningstar) && fairies.Count(c => c.IsCode(Token) ||
                (c.Location == CardLocation.MonsterZone ? c.Level : c.Data.Level) >= 6) >= 2 ||
                Bot.HasInExtra(First) && fairies.Count >= 3;
        }

        private bool WantFirst()
        {
            return Field(Eveningstar) || Duel.Player == 1 ||
                EnemyBoard() && (Hand(Morningstar) || Grave(Morningstar));
        }

        // Re-evaluate the legal GY effects before paying and again from the offered target list.
        // On the second pass the copying link itself has already been appended to the chain.
        private IEnumerable<int> CopyOrder(ChainInfo preceding)
        {
            if (MonsterEffect(preceding))
                yield return Sanctified;
            if (CanFuse() && (Duel.Player == 1 && (Enemy.GetMonsterCount() > 0 || Enemy.GetSpellCount() >= 2) ||
                Duel.Player == 0 && (!Field(Eveningstar) || EnemyBoard() && (Hand(Morningstar) || Grave(Morningstar)))))
                yield return Dance;
            if (EnemyBoard() && (Duel.Player == 0 || preceding != null || Enemy.BattlingMonster != null))
                yield return Rebellion;
            if (Duel.Player == 0 && preceding == null)
            {
                if (DefaultCheckWhetherBotCanSearch())
                    yield return Banishment;
                if (CanRevive())
                    yield return Contact;
            }
        }

        private bool CopyEffect()
        {
            if (!Ready() || Bot.LifePoints <= 1000 || Duel.Phase == DuelPhase.Damage ||
                Duel.Phase == DuelPhase.DamageCal || Duel.CurrentChain.Count > 0 && !Respond())
                return false;
            return CopyOrder(Duel.CurrentChainInfo.LastOrDefault()).Any(Grave);
        }

        private int[] SearchOrder(int source)
        {
            if (source == Gulgolet && !Field(Eveningstar) && !Hand(Dance))
                return new[] { Dance, Banishment, Contact, Ixchel };
            if (!normalSpent && !Hand(Djehuty) && !Field(Djehuty) && Duel.Player == 0)
                return new[] { Djehuty, Ixchel, Gulgolet, Indulged };
            if (source == Condemned)
                return new[] { Hand(Ixchel) ? Morningstar : Ixchel, Gulgolet, Superbia };
            if (!Field(Eveningstar) && !Hand(Dance) && CanFuse())
                return new[] { Dance, Contact, Ixchel };
            if (!Field(Eveningstar) && (Grave(Gulgolet) || Grave(Superbia)) && !Hand(Contact))
                return new[] { Contact, Dance, Ixchel };
            if (Duel.Player == 1)
                return new[] { !Grave(Morningstar) && !Hand(Morningstar) ? Morningstar : Ixchel,
                    Djehuty, Ixchel, Indulged };
            if (!Hand(Ixchel) && !Grave(Ixchel) && !Field(Ixchel))
                return new[] { Ixchel, Morningstar, Contact };
            if (Grave(Indulged) && Field(Condemned))
                return new[] { Bot.HasInSpellZone(Contact) || Hand(Contact) ? Gulgolet : Contact,
                    Morningstar, Gulgolet, Ixchel };
            if (Field(Condemned) && Field(Herald) && !Hand(Rebellion))
                return new[] { Rebellion, Morningstar, Contact };
            return new[] { Grave(Morningstar) || Hand(Morningstar) ? Gulgolet : Morningstar,
                Contact, Ixchel, Djehuty, Rebellion };
        }

        private IList<ClientCard> SelectSet(IList<ClientCard> cards, int min, int max)
        {
            int spell = banishmentUsed || Hand(Banishment) || !DefaultCheckWhetherBotCanSearch()
                ? Contact : Banishment;
            int trap = Hand(Sanctified) || Bot.HasInSpellZone(Sanctified) ? Rebellion : Sanctified;
            // SelectSubGroup usually asks for one card at a time, sometimes from several copies.
            var spells = cards.Where(c => c.IsCode(Banishment, Dance, Contact)).ToList();
            var traps = cards.Where(c => c.IsCode(Sanctified, Rebellion)).ToList();
            var spellPick = Prefer(spells, 1, 1, spell, Contact, Banishment, Dance);
            var trapPick = Prefer(traps, 1, 1, trap, Sanctified, Rebellion);
            if (min == 2 && max >= 2 && spellPick != null && trapPick != null)
                return new List<ClientCard> { spellPick[0], trapPick[0] };
            return min > 1 ? null : spellPick ?? trapPick;
        }

        private int MaterialCost(ClientCard c)
        {
            if (c.Controller == 1)
                return c.IsFaceup() ? 0 : 100;
            if (fusionChoice == First && c.CurrentCode == Morningstar)
                return -1;
            if (c.IsCode(Token))
                return 1;
            if (c.IsCode(Eveningstar, First))
                return 10;
            if (c.IsCode(Morningstar))
                return 8;
            if (c.Location == CardLocation.Grave)
                return c.IsCode(Djehuty, Gulgolet) ? 3 : 2;
            if (c.Location == CardLocation.Hand)
                return 5;
            return 7;
        }

        private IList<ClientCard> ChooseFusion(IList<ClientCard> cards, int min, int max)
        {
            IList<ClientCard> result = Prefer(cards, min, max, WantFirst() ? First : Eveningstar, Eveningstar, First);
            if (result != null && result.Count == 1)
                fusionChoice = result[0].Id;
            return result;
        }

        private IList<ClientCard> Revive(IList<ClientCard> cards, int min, int max)
        {
            if (!djehutyUsed && !Field(Eveningstar))
                return Prefer(cards, min, max, Djehuty, Gulgolet, Superbia, Ixchel, Nasten);
            if (Field(Condemned) && Grave(Indulged) && !Field(Herald))
                return Prefer(cards, min, max, Field(Ixchel) ? Indulged : Ixchel, Indulged, Superbia);
            return Prefer(cards, min, max, First, Eveningstar, Superbia, Ixchel, Nasten, Gulgolet, Djehuty);
        }

        private IList<ClientCard> TrapTarget(IList<ClientCard> cards, int min, int max, int hint)
        {
            if (hint == HintMsg.Disable && Duel.SolvingChainIndex > 1)
            {
                ChainInfo preceding = Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2];
                if (MonsterEffect(preceding) && cards.Contains(preceding.RelatedCard) && min <= 1)
                    return new List<ClientCard> { preceding.RelatedCard };
            }
            return Threat(cards, min, max);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (cards.Count == 0 || max < 1)
                return null;
            CardLocation zone = cards[0].Location;
            if (source == Morningstar && hint == HintMsg.SpSummon)
            {
                int[] order = { Djehuty, Gulgolet, Ixchel, Nasten, Superbia, Ukoback, Indulged };
                var picks = cards.Where(c => c.Controller == 0).GroupBy(c => c.Id)
                    .Select(g => g.OrderByDescending(c => c.Location == CardLocation.Deck).First())
                    .OrderBy(c => Array.IndexOf(order, c.Id)).Take(max).ToList();
                return picks.Count >= min ? picks : null;
            }
            if (source == Colchica)
                return cards.Where(c => c.Controller == 0 || c.IsFaceup()).Distinct()
                    .OrderByDescending(c => c.BaseAttack > 0 ? c.BaseAttack : c.Data?.Attack ?? 0)
                    .Take(Math.Max(1, min)).ToList();
            if (source == Kambi && zone == CardLocation.Deck)
                return Prefer(cards, min, max, Nightshade);
            if (source == Djehuty && zone == CardLocation.Deck)
            {
                bool indulge = banishmentUsed && Live(Nasten) && Bot.HasInDeck(Gulgolet) &&
                    DefaultCheckWhetherBotCanSearch() && !Field(Condemned);
                return Prefer(cards, min, max, indulge ? Indulged : Gulgolet, Gulgolet, Ukoback, Indulged, Ixchel);
            }
            if (source == Djehuty && zone == CardLocation.Grave)
                return Prefer(cards, min, max, Grave(Indulged) && Grave(Ixchel) && !Bot.HasInSpellZone(Contact) ?
                    Contact : Gulgolet, Gulgolet, Contact, Sanctified, Rebellion, Ixchel, Banishment);
            if (source == Indulged)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, Nasten, Superbia);
                var pair = cards.Where(c => c.Controller == 0 && (c.Location == CardLocation.Deck || c.IsCode(Nasten)))
                    .GroupBy(c => c.Id).Select(g => g.First()).ToList();
                return Prefer(pair, min, max, Nasten, Gulgolet, Ixchel, Superbia);
            }
            if (source == Ukoback)
                return Prefer(cards, min, max, !Grave(Gulgolet) ? Gulgolet : Morningstar, Dance, Contact, Superbia);
            if (source == Herald || (source == Sanctified || source == Rebellion) && hint == HintMsg.ToGrave)
                return cards.Distinct().OrderBy(c => c.IsCode(Gulgolet) ? 0 :
                    c.Location == CardLocation.Hand ? 1 : c.IsCode(First, Eveningstar) ? 9 : 4)
                    .ThenBy(DiscardCost).Take(Math.Max(1, min)).ToList();

            bool copying = source == Eveningstar || source == Ixchel || source == Nasten;
            if ((source == Condemned || source == Ixchel || source == Nasten) && zone == CardLocation.Hand &&
                Duel.GetCurrentSolvingChainInfo() == null)
                return cards.Distinct().OrderBy(DiscardCost).Take(Math.Max(1, min)).ToList();
            if (copying && hint == HintMsg.Target && zone == CardLocation.Grave)
            {
                ChainInfo preceding = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
                return Prefer(cards, min, max, CopyOrder(preceding).ToArray());
            }
            if (source == Eveningstar && hint == HintMsg.Set)
                return SelectSet(cards, min, max);
            if (source == Dance || copying)
            {
                if (zone == CardLocation.Extra)
                    return ChooseFusion(cards, min, max);
                if (hint == HintMsg.FusionMaterial)
                    return cards.Distinct().OrderBy(MaterialCost).Take(Math.Max(1, min)).ToList();
            }
            if ((source == Sanctified || source == Rebellion || copying) &&
                (hint == HintMsg.Disable || hint == HintMsg.Destroy))
                return TrapTarget(cards, min, max, hint);
            if (source == First || source == Superbia || source == Contact ||
                copying && hint == HintMsg.SpSummon && zone == CardLocation.Grave)
                return Revive(cards, min, max);
            if (zone == CardLocation.Deck && (source == Banishment || source == Gulgolet ||
                source == Condemned || copying && hint == HintMsg.AddToHand))
                return Prefer(cards, min, max, SearchOrder(source));
            return null;
        }

        public override int OnSelectOption(IList<int> options)
        {
            if (morningstarSummon && Duel.CurrentChain.Count == 0)
            {
                int alternative = options.IndexOf(Util.GetStringId(Condemned, 0));
                if (alternative >= 0)
                    return alternative;
            }
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(Condemned))
            {
                int choice = options.IndexOf(DefaultCheckWhetherBotCanSearch() ? 1190 : 1191);
                if (choice >= 0)
                    return choice;
            }
            return base.OnSelectOption(options);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == First || cardId == Eveningstar) && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            if ((cardId == Token || cardId == Nightshade || cardId == Kambi) &&
                positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
