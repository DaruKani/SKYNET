using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    [Deck("Darklord", "AI_Darklord")]
    public class DarklordExecutor : RouteExecutor
    {
        public static class CardId
        {
            // Monsters
            public const int Djehuty = 10426067; // Darklord Djehuty
            public const int Gulgolet = 84031359; // Darklord Gulgolet
            public const int Kambi = 12500059; // Dawn Angel Kambi
            public const int Nightshade = 86825114; // Trickstar Nightshade
            public const int Indulged = 82773292; // Indulged Darklord
            public const int Nasten = 25339070; // Darklord Nasten
            public const int Ixchel = 52840267; // Darklord Ixchel
            public const int Morningstar = 25451652; // Darklord Morningstar
            public const int Superbia = 11260714; // Darklord Superbia
            public const int Ukoback = 92807548; // Darklord Ukoback
            public const int AshBlossomJoyousSpring = 14558127; // Ash Blossom & Joyous Spring
            public const int MaxxC = 23434538; // Maxx "C"

            // Spell Cards
            public const int Banishment = 87112784; // Banishment of the Darklords
            public const int Contact = 14517422; // Darklord Contact
            public const int Dance = 99941223; // Darklord Dance
            public const int CalledByTheGrave = 24224830; // Called by the Grave

            // Trap Cards
            public const int Sanctified = 48152161; // The Sanctified Darklord
            public const int Rebellion = 50501121; // Darklord Rebellion
            public const int InfiniteImpermanence = 10045474; // Infinite Impermanence

            // Extra Deck
            public const int Eveningstar = 10136446; // Darklord Eveningstar
            public const int First = 4167084; // The First Darklord
            public const int Herald = 46935289; // Herald of Mirage Lights
            public const int Condemned = 35306215; // Condemned Darklord
            public const int Colchica = 298846; // Trickstar Colchica

            // Other card references
            public const int Token = 84031360; // Darklord Token
        }

        // A paid cost or attempted summon can matter even if the corresponding effect is stopped.
        private bool normalSpent;
        private bool djehutyUsed;
        private bool banishmentUsed;
        private bool tokensUsed;
        private int fusionChoice;
        private bool morningstarSummon;
        private bool ixchelDiscard;

        public DarklordExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            // Herald's other trigger retrieves Ritual cards, which are absent from this build.
            AddExecutor(ExecutorType.Activate, CardId.Herald, () => Ready() && Respond() &&
                Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.Activate, CardId.Sanctified, () => Ready() && Respond() &&
                MonsterEffect(Duel.CurrentChainInfo.LastOrDefault()) && HasTrapCost());
            AddExecutor(ExecutorType.Activate, CardId.First, FirstEffect);
            AddExecutor(ExecutorType.Activate, CardId.Morningstar, () => Ready() &&
                (ActivateDescription == Util.GetStringId(CardId.Morningstar, 1)
                    ? Bot.Deck.Count > Bot.GetMonsterCount() + Enemy.GetMonsterCount() + 2
                    : Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Effect))));
            AddExecutor(ExecutorType.Activate, CardId.Eveningstar, EveningstarEffect);
            AddExecutor(ExecutorType.Activate, CardId.Rebellion, () => Ready() && HasTrapCost() && EnemyBoard() &&
                (Respond() || Enemy.BattlingMonster != null || Duel.Player == 0 && Duel.CurrentChain.Count == 0));

            AddExecutor(ExecutorType.Activate, CardId.Djehuty, () => Ready() && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.Activate, CardId.Gulgolet, () => Ready() &&
                (Card.Location == CardLocation.MonsterZone || DefaultCheckWhetherBotCanSearch()));
            AddExecutor(ExecutorType.Activate, CardId.Indulged, () => Ready() && DefaultCheckWhetherBotCanSearch() &&
                Live(CardId.Nasten) && (Bot.HasInDeck(CardId.Gulgolet) || Bot.HasInDeck(CardId.Ixchel)));
            AddExecutor(ExecutorType.Activate, CardId.Ukoback, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Superbia, Ready);
            AddExecutor(ExecutorType.Activate, CardId.Nightshade, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.Activate, CardId.Colchica, () => Ready() && Card.Location == CardLocation.Grave);
            AddExecutor(ExecutorType.Activate, CardId.Condemned, () => Ready() &&
                (Duel.Phase == DuelPhase.End || Bot.Hand.Any(c => DiscardCost(c) < 8)));
            AddExecutor(ExecutorType.Activate, CardId.Ixchel, () => Card.Location == CardLocation.MonsterZone && CopyEffect());
            AddExecutor(ExecutorType.Activate, CardId.Nasten, () => Card.Location == CardLocation.MonsterZone && CopyEffect());

            AddExecutor(ExecutorType.Summon, CardId.Djehuty);
            AddExecutor(ExecutorType.SpSummon, CardId.Herald, HeraldLink);
            AddExecutor(ExecutorType.SpSummon, CardId.Condemned, CondemnedLink);
            AddExecutor(ExecutorType.Activate, CardId.Dance, () => Ready() && !Field(CardId.Eveningstar) && CanFuse());
            AddExecutor(ExecutorType.Activate, CardId.Banishment, () => Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, CardId.Kambi, KambiEffect);
            // A drawn Nightshade still makes Colchica and revives as the
            // second Fairy for Condemned. Kambi only recruits from the Deck.
            AddExecutor(ExecutorType.Summon, CardId.Nightshade, () => !normalSpent &&
                !Field(CardId.Condemned) && !Field(CardId.Eveningstar) && Bot.Hand.Count >= 2 &&
                Bot.HasInExtra(CardId.Colchica) && Bot.HasInExtra(CardId.Condemned));
            AddExecutor(ExecutorType.SpSummon, CardId.Colchica, () => Field(CardId.Nightshade) && !Field(CardId.Colchica));
            AddExecutor(ExecutorType.Activate, CardId.Ixchel, DrawPair);
            AddExecutor(ExecutorType.Activate, CardId.Djehuty, RecoverCard);
            AddExecutor(ExecutorType.Activate, CardId.Contact, () => Ready() && CanRevive());
            AddExecutor(ExecutorType.Summon, CardId.Morningstar, TributeMorningstar);
            AddExecutor(ExecutorType.Summon, CardId.Ukoback);
            AddExecutor(ExecutorType.Summon, CardId.Indulged, () => Hand(CardId.Dance) || Hand(CardId.Ixchel) || Field(CardId.Condemned));
            AddExecutor(ExecutorType.Activate, CardId.Nasten, SummonNasten);
            AddExecutor(ExecutorType.Activate, CardId.Dance, () => Ready() && CanFuse() && WantFirst());
            FinishRoutes();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            normalSpent = djehutyUsed = banishmentUsed = tokensUsed = morningstarSummon = false;
            ixchelDiscard = false;
            fusionChoice = 0;
        }

        public override void OnChainEnd()
        {
            base.OnChainEnd();
            fusionChoice = 0;
            ixchelDiscard = false;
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
            ixchelDiscard = false;
            if (player != 0 || card == null)
                return;
            if (card.IsCode(CardId.Banishment))
                banishmentUsed = true;
            if (card.Location == CardLocation.MonsterZone)
            {
                if (card.IsCode(CardId.Djehuty))
                    djehutyUsed = true;
                if (card.IsCode(CardId.Gulgolet))
                    tokensUsed = true;
            }
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            morningstarSummon = false;
            ixchelDiscard = false;
        }

        // If the normal summon remains after an interrupted Kambi line, Condemned can
        // supply the two Tributes from the GY. Otherwise only spend surplus bodies.
        private bool TributeMorningstar()
        {
            if (normalSpent || !Enemy.GetFaceupMonsters().Any(c => c.HasType(CardType.Effect)) ||
                (Grave(CardId.Dance) && Field(CardId.Eveningstar)))
                return false;
            bool alternative = Bot.HasInMonstersZone(CardId.Condemned, notDisabled: true, faceUp: true) &&
                Bot.Graveyard.Count(c => c.Data != null && c.Data.HasType(CardType.Monster)) >= 2 &&
                !resolvedEffectIdList.Contains(_CardId.ArtifactLancea);
            if (!alternative && Bot.GetFaceupMonsters().Count(c => c.IsCode(CardId.Token, CardId.Djehuty, CardId.Ukoback, CardId.Gulgolet)) < 2)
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
                    .OrderBy(c => c.IsCode(CardId.Token, CardId.Gulgolet) ? 0 : c.IsCode(CardId.Eveningstar, CardId.First, CardId.Herald) ? 2 : 1)
                    .ThenBy(c => c.Attack).ToList();
                return AI.FindTributeSelection(offered, min, max);
            }
            return base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max,
            int hint, bool cancelable)
        {
            // Ixchel pays for the draw before its own chain link is visible.
            if (ixchelDiscard && Duel.CurrentChain.Count == 0 && hint == HintMsg.Discard &&
                min == 1 && max == 1 && cards.Count > 0 &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Hand && DarklordCard(c)))
            {
                ixchelDiscard = false;
                return new[] { cards.OrderBy(DiscardCost).First() };
            }
            if (morningstarSummon && Duel.CurrentChain.Count == 0 && hint == HintMsg.Remove &&
                cards.All(c => c.Controller == 0 && c.Location == CardLocation.Grave))
                return cards.Distinct().OrderBy(c => c.IsCode(CardId.Kambi, CardId.Colchica, CardId.Nightshade) ? 0 :
                    c.IsCode(CardId.Gulgolet, CardId.Djehuty, CardId.Superbia) ? 2 : 1).Take(min).ToList();
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        private bool KambiEffect()
        {
            if (!Ready() || !Bot.HasInDeck(CardId.Nightshade) || Field(CardId.Condemned) || Field(CardId.Eveningstar))
                return false;
            if (Card.Location == CardLocation.Hand)
                return !Hand(CardId.Djehuty) && Bot.Hand.Count >= 2 && !Field(CardId.Kambi);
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
            if (Card.IsCode(CardId.Herald) && a.Attribute != b.Attribute)
                return false;
            AI.SelectMaterials(new List<ClientCard> { a, b });
            return true;
        }

        private bool HeraldLink()
        {
            if (Field(CardId.Herald))
                return false;
            return Link(CardId.Djehuty, CardId.Gulgolet) || Link(CardId.Condemned, CardId.Indulged) || Link(CardId.Ukoback, CardId.Gulgolet);
        }

        private bool CondemnedLink()
        {
            if (Field(CardId.Condemned) || Field(CardId.Eveningstar) || Bot.Hand.Count == 0)
                return false;
            return Link(CardId.Colchica, CardId.Nightshade) || Link(CardId.Djehuty, CardId.Indulged) ||
                Link(CardId.Djehuty, CardId.Gulgolet) || Link(CardId.Djehuty, CardId.Ukoback);
        }

        private static bool DarklordCard(ClientCard c)
        {
            return c.HasSetcode(0xef);
        }

        private bool HasTrapCost()
        {
            return Bot.Hand.Any(c => DarklordCard(c) && c.Data != null && c.Data.HasType(CardType.Monster)) ||
                Bot.GetFaceupMonsters().Any(c => DarklordCard(c) && !c.IsCode(CardId.Eveningstar, CardId.First, CardId.Token));
        }

        private int DiscardCost(ClientCard c)
        {
            if (c.IsCode(CardId.Rebellion) && Field(CardId.Eveningstar) && Field(CardId.Herald) &&
                !Bot.HasInSpellZone(CardId.Rebellion) && Bot.Hand.Count(h => h.IsCode(CardId.Rebellion)) == 1)
                return 9;
            if (c.IsCode(CardId.Gulgolet))
                return 0;
            if (c.IsCode(CardId.Morningstar, CardId.Superbia))
                return 1;
            if (Bot.Hand.Count(h => h.Id == c.Id) > 1 || c.IsCode(CardId.Nightshade, CardId.Kambi))
                return 2;
            if (c.IsCode(CardId.Djehuty) && !normalSpent || c.IsCode(CardId.Dance) && !Field(CardId.Eveningstar) ||
                c.IsCode(CardId.Banishment) && !banishmentUsed)
                return 9;
            if (c.IsCode(CardId.Contact) && Grave(CardId.Djehuty) && Field(CardId.Condemned))
                return 2;
            return c.IsCode(CardId.Sanctified, CardId.Rebellion, CardId.Nasten, CardId.Indulged) ? 3 : 5;
        }

        private bool DrawPair()
        {
            if (Card.Location != CardLocation.Hand || !Ready() || !DefaultCheckWhetherBotCanDraw() ||
                Bot.Deck.Count <= 2)
                return false;
            if (!Bot.Hand.Any(c => c != Card && DarklordCard(c) && DiscardCost(c) < 8))
            {
                // With no starter or Fusion pair, Ixchel can trade a stranded
                // Dance for two draws and leave Dance available for copying.
                if (!Hand(CardId.Dance) || Bot.GetMonsterCount() != 0 || CanFuse() ||
                    Bot.Hand.Any(c => c.IsCode(CardId.Banishment, CardId.Kambi, CardId.Djehuty,
                        CardId.Nightshade, CardId.Indulged, CardId.Ukoback)) ||
                    (Hand(CardId.Contact) && CanRevive()))
                    return false;
            }

            // Kambi's board needs a Fairy for Herald and a Darklord for the traps.
            // Keep Ixchel and the recovered Gulgolet when the only other cost is Rebellion.
            if (Field(CardId.Herald) && Field(CardId.Eveningstar) && Bot.HasInHandOrInSpellZone(CardId.Rebellion) &&
                Bot.HasInHandOrInSpellZone(CardId.Sanctified) &&
                Bot.Hand.Count(c => DarklordCard(c) && c.Data != null && c.Data.HasType(CardType.Monster)) <= 2)
                return false;
            ixchelDiscard = true;
            return true;
        }

        private bool SummonNasten()
        {
            return Card.Location == CardLocation.Hand && Ready() && !Field(CardId.Eveningstar) &&
                Bot.Hand.Count(c => c != Card && DarklordCard(c) && DiscardCost(c) < 8) >= 2 &&
                (Hand(CardId.Gulgolet) || Hand(CardId.Contact) || Hand(CardId.Dance) || Grave(CardId.Dance) || Grave(CardId.Banishment));
        }

        private bool RecoverCard()
        {
            // Keep Dance in the GY for the opposing turn. Recovery from the GY works under Droll.
            return Ready() && Card.Location == CardLocation.Grave &&
                Bot.Graveyard.Any(c => c != Card && c.IsCode(CardId.Gulgolet, CardId.Contact, CardId.Ixchel, CardId.Sanctified,
                    CardId.Rebellion, CardId.Banishment, CardId.Nasten, CardId.Indulged));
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
            if (ActivateDescription == Util.GetStringId(CardId.First, 0) ||
                ActivateDescription <= 0 && (AI.SelectingEffectYn || Duel.LastSummonedCards.Contains(Card)))
                return EnemyBoard();
            return Bot.LifePoints > 1000 && Duel.CurrentChain.Count == 0 &&
                (CanRevive() || Hand(CardId.Djehuty) || Hand(CardId.Gulgolet) || Hand(CardId.Ixchel));
        }

        private bool EveningstarEffect()
        {
            if (!Ready())
                return false;
            if (ActivateDescription == Util.GetStringId(CardId.Eveningstar, 0) ||
                ActivateDescription <= 0 && (AI.SelectingEffectYn || Duel.LastSummonedCards.Contains(Card)))
                return true;
            return CopyEffect();
        }

        private bool CanRevive()
        {
            return Grave(CardId.Ixchel) || Grave(CardId.Nasten) || Grave(CardId.Superbia) || Grave(CardId.Eveningstar) || Grave(CardId.First) ||
                Grave(CardId.Djehuty) && !djehutyUsed || Grave(CardId.Gulgolet) && !tokensUsed ||
                Grave(CardId.Indulged) && Field(CardId.Condemned) && !Field(CardId.Herald);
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
                .Where(c => !c.IsCode(CardId.Eveningstar, CardId.First) && DarklordCard(c) && c.Data != null &&
                    c.Data.HasType(CardType.Monster)).ToList();
            return Bot.HasInExtra(CardId.Eveningstar) && fairies.Count(c => c.IsCode(CardId.Token) ||
                (c.Location == CardLocation.MonsterZone ? c.Level : c.Data.Level) >= 6) >= 2 ||
                Bot.HasInExtra(CardId.First) && fairies.Count >= 3;
        }

        private bool WantFirst()
        {
            return Field(CardId.Eveningstar) || Duel.Player == 1 ||
                EnemyBoard() && (Hand(CardId.Morningstar) || Grave(CardId.Morningstar));
        }

        // Re-evaluate the legal GY effects before paying and again from the offered target list.
        // On the second pass the copying link itself has already been appended to the chain.
        private IEnumerable<int> CopyOrder(ChainInfo preceding)
        {
            if (MonsterEffect(preceding))
                yield return CardId.Sanctified;
            if (CanFuse() && (Duel.Player == 1 && (Enemy.GetMonsterCount() > 0 || Enemy.GetSpellCount() >= 2) ||
                Duel.Player == 0 && (!Field(CardId.Eveningstar) || EnemyBoard() && (Hand(CardId.Morningstar) || Grave(CardId.Morningstar)))))
                yield return CardId.Dance;
            if (EnemyBoard() && (Duel.Player == 0 || preceding != null || Enemy.BattlingMonster != null))
                yield return CardId.Rebellion;
            if (Duel.Player == 0 && preceding == null)
            {
                if (DefaultCheckWhetherBotCanSearch())
                    yield return CardId.Banishment;
                if (CanRevive())
                    yield return CardId.Contact;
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
            if (source == CardId.Gulgolet && !Field(CardId.Eveningstar) && !Hand(CardId.Dance))
                return new[] { CardId.Dance, CardId.Banishment, CardId.Contact, CardId.Ixchel };
            if (!normalSpent && !Hand(CardId.Djehuty) && !Field(CardId.Djehuty) && Duel.Player == 0)
                return new[] { CardId.Djehuty, CardId.Ixchel, CardId.Gulgolet, CardId.Indulged };
            if (source == CardId.Condemned)
                return new[] { Hand(CardId.Ixchel) ? CardId.Morningstar : CardId.Ixchel, CardId.Gulgolet, CardId.Superbia };
            if (!Field(CardId.Eveningstar) && !Hand(CardId.Dance) && CanFuse())
                return new[] { CardId.Dance, CardId.Contact, CardId.Ixchel };
            if (!Field(CardId.Eveningstar) && (Grave(CardId.Gulgolet) || Grave(CardId.Superbia)) && !Hand(CardId.Contact))
                return new[] { CardId.Contact, CardId.Dance, CardId.Ixchel };
            if (Duel.Player == 1)
                return new[] { !Grave(CardId.Morningstar) && !Hand(CardId.Morningstar) ? CardId.Morningstar : CardId.Ixchel,
                    CardId.Djehuty, CardId.Ixchel, CardId.Indulged };
            if (!Hand(CardId.Ixchel) && !Grave(CardId.Ixchel) && !Field(CardId.Ixchel))
                return new[] { CardId.Ixchel, CardId.Morningstar, CardId.Contact };
            if (Grave(CardId.Indulged) && Field(CardId.Condemned))
                return new[] { Bot.HasInSpellZone(CardId.Contact) || Hand(CardId.Contact) ? CardId.Gulgolet : CardId.Contact,
                    CardId.Morningstar, CardId.Gulgolet, CardId.Ixchel };
            if (Field(CardId.Condemned) && Field(CardId.Herald) && !Hand(CardId.Rebellion))
                return new[] { CardId.Rebellion, CardId.Morningstar, CardId.Contact };
            return new[] { Grave(CardId.Morningstar) || Hand(CardId.Morningstar) ? CardId.Gulgolet : CardId.Morningstar,
                CardId.Contact, CardId.Ixchel, CardId.Djehuty, CardId.Rebellion };
        }

        private IList<ClientCard> SelectSet(IList<ClientCard> cards, int min, int max)
        {
            int spell = banishmentUsed || Hand(CardId.Banishment) || !DefaultCheckWhetherBotCanSearch()
                ? CardId.Contact : CardId.Banishment;
            int trap = Hand(CardId.Sanctified) || Bot.HasInSpellZone(CardId.Sanctified) ? CardId.Rebellion : CardId.Sanctified;
            // SelectSubGroup usually asks for one card at a time, sometimes from several copies.
            var spells = cards.Where(c => c.IsCode(CardId.Banishment, CardId.Dance, CardId.Contact)).ToList();
            var traps = cards.Where(c => c.IsCode(CardId.Sanctified, CardId.Rebellion)).ToList();
            var spellPick = Prefer(spells, 1, 1, spell, CardId.Contact, CardId.Banishment, CardId.Dance);
            var trapPick = Prefer(traps, 1, 1, trap, CardId.Sanctified, CardId.Rebellion);
            if (min == 2 && max >= 2 && spellPick != null && trapPick != null)
                return new List<ClientCard> { spellPick[0], trapPick[0] };
            return min > 1 ? null : spellPick ?? trapPick;
        }

        private int MaterialCost(ClientCard c)
        {
            if (c.Controller == 1)
                return c.IsFaceup() ? 0 : 100;
            if (fusionChoice == CardId.First && c.CurrentCode == CardId.Morningstar)
                return -1;
            if (c.IsCode(CardId.Token))
                return 1;
            if (c.IsCode(CardId.Eveningstar, CardId.First))
                return 10;
            if (c.IsCode(CardId.Morningstar))
                return 8;
            if (c.Location == CardLocation.Grave)
                return c.IsCode(CardId.Djehuty, CardId.Gulgolet) ? 3 : 2;
            if (c.Location == CardLocation.Hand)
                return 5;
            return 7;
        }

        private IList<ClientCard> ChooseFusion(IList<ClientCard> cards, int min, int max)
        {
            IList<ClientCard> result = Prefer(cards, min, max, WantFirst() ? CardId.First : CardId.Eveningstar, CardId.Eveningstar, CardId.First);
            if (result != null && result.Count == 1)
                fusionChoice = result[0].Id;
            return result;
        }

        private IList<ClientCard> Revive(IList<ClientCard> cards, int min, int max)
        {
            if (!djehutyUsed && !Field(CardId.Eveningstar))
                return Prefer(cards, min, max, CardId.Djehuty, CardId.Gulgolet, CardId.Superbia, CardId.Ixchel, CardId.Nasten);
            if (Field(CardId.Condemned) && Grave(CardId.Indulged) && !Field(CardId.Herald))
                return Prefer(cards, min, max, Field(CardId.Ixchel) ? CardId.Indulged : CardId.Ixchel, CardId.Indulged, CardId.Superbia);
            return Prefer(cards, min, max, CardId.First, CardId.Eveningstar, CardId.Superbia, CardId.Ixchel, CardId.Nasten, CardId.Gulgolet, CardId.Djehuty);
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
            if (source == CardId.Morningstar && hint == HintMsg.SpSummon)
            {
                int[] order = { CardId.Djehuty, CardId.Gulgolet, CardId.Ixchel, CardId.Nasten, CardId.Superbia, CardId.Ukoback, CardId.Indulged };
                var picks = cards.Where(c => c.Controller == 0).GroupBy(c => c.Id)
                    .Select(g => g.OrderByDescending(c => c.Location == CardLocation.Deck).First())
                    .OrderBy(c => Array.IndexOf(order, c.Id)).Take(max).ToList();
                return picks.Count >= min ? picks : null;
            }
            if (source == CardId.Colchica)
                return cards.Where(c => c.Controller == 0 || c.IsFaceup()).Distinct()
                    .OrderByDescending(c => c.BaseAttack > 0 ? c.BaseAttack : c.Data?.Attack ?? 0)
                    .Take(Math.Max(1, min)).ToList();
            if (source == CardId.Kambi && zone == CardLocation.Deck)
                return Prefer(cards, min, max, CardId.Nightshade);
            if (source == CardId.Djehuty && zone == CardLocation.Deck)
            {
                bool indulge = banishmentUsed && Live(CardId.Nasten) && Bot.HasInDeck(CardId.Gulgolet) &&
                    DefaultCheckWhetherBotCanSearch() && !Field(CardId.Condemned);
                return Prefer(cards, min, max, indulge ? CardId.Indulged : CardId.Gulgolet, CardId.Gulgolet, CardId.Ukoback, CardId.Indulged, CardId.Ixchel);
            }
            if (source == CardId.Djehuty && zone == CardLocation.Grave)
                return Prefer(cards, min, max, Grave(CardId.Indulged) && Grave(CardId.Ixchel) && !Bot.HasInSpellZone(CardId.Contact) ?
                    CardId.Contact : CardId.Gulgolet, CardId.Gulgolet, CardId.Contact, CardId.Sanctified, CardId.Rebellion, CardId.Ixchel, CardId.Banishment);
            if (source == CardId.Indulged)
            {
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, CardId.Nasten, CardId.Superbia);
                var pair = cards.Where(c => c.Controller == 0 && (c.Location == CardLocation.Deck || c.IsCode(CardId.Nasten)))
                    .GroupBy(c => c.Id).Select(g => g.First()).ToList();
                return Prefer(pair, min, max, CardId.Nasten, CardId.Gulgolet, CardId.Ixchel, CardId.Superbia);
            }
            if (source == CardId.Ukoback)
                return Prefer(cards, min, max, !Grave(CardId.Gulgolet) ? CardId.Gulgolet : CardId.Morningstar, CardId.Dance, CardId.Contact, CardId.Superbia);
            if (source == CardId.Herald || (source == CardId.Sanctified || source == CardId.Rebellion) && hint == HintMsg.ToGrave)
                return cards.Distinct().OrderBy(c => c.IsCode(CardId.Gulgolet) ? 0 :
                    c.Location == CardLocation.Hand ? 1 : c.IsCode(CardId.First, CardId.Eveningstar) ? 9 : 4)
                    .ThenBy(DiscardCost).Take(Math.Max(1, min)).ToList();

            bool copying = source == CardId.Eveningstar || source == CardId.Ixchel || source == CardId.Nasten;
            if ((source == CardId.Condemned || source == CardId.Ixchel || source == CardId.Nasten) && zone == CardLocation.Hand &&
                Duel.GetCurrentSolvingChainInfo() == null)
                return cards.Distinct().OrderBy(DiscardCost).Take(Math.Max(1, min)).ToList();
            if (copying && hint == HintMsg.Target && zone == CardLocation.Grave)
            {
                ChainInfo preceding = Duel.CurrentChainInfo.Reverse().Skip(1).FirstOrDefault();
                return Prefer(cards, min, max, CopyOrder(preceding).ToArray());
            }
            if (source == CardId.Eveningstar && hint == HintMsg.Set)
                return SelectSet(cards, min, max);
            if (source == CardId.Dance || copying)
            {
                if (zone == CardLocation.Extra)
                    return ChooseFusion(cards, min, max);
                if (hint == HintMsg.FusionMaterial)
                    return cards.Distinct().OrderBy(MaterialCost).Take(Math.Max(1, min)).ToList();
            }
            if ((source == CardId.Sanctified || source == CardId.Rebellion || copying) &&
                (hint == HintMsg.Disable || hint == HintMsg.Destroy))
                return TrapTarget(cards, min, max, hint);
            if (source == CardId.First || source == CardId.Superbia || source == CardId.Contact ||
                copying && hint == HintMsg.SpSummon && zone == CardLocation.Grave)
                return Revive(cards, min, max);
            if (zone == CardLocation.Deck && (source == CardId.Banishment || source == CardId.Gulgolet ||
                source == CardId.Condemned || copying && hint == HintMsg.AddToHand))
                return Prefer(cards, min, max, SearchOrder(source));
            return null;
        }

        public override int OnSelectOption(IList<int> options)
        {
            if (morningstarSummon && Duel.CurrentChain.Count == 0)
            {
                int alternative = options.IndexOf(Util.GetStringId(CardId.Condemned, 0));
                if (alternative >= 0)
                    return alternative;
            }
            ChainInfo link = RouteLink();
            if (link != null && link.IsActivateCode(CardId.Condemned))
            {
                int choice = options.IndexOf(DefaultCheckWhetherBotCanSearch() ? 1190 : 1191);
                if (choice >= 0)
                    return choice;
            }
            return base.OnSelectOption(options);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == CardId.First || cardId == CardId.Eveningstar) && positions.Contains(CardPosition.FaceUpAttack))
                return CardPosition.FaceUpAttack;
            if ((cardId == CardId.Token || cardId == CardId.Nightshade || cardId == CardId.Kambi) &&
                positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }
    }
}
