using System;
using System.Collections.Generic;
using System.Linq;
using YGOSharp.OCGWrapper.Enums;

namespace WindBot.Game.AI.Decks
{
    // The host offers Synchros both as monsters
    // and as Continuous Spells. A placement must never count as a material.
    [Deck("Angelechy", "AI_Angelechy")]
    public sealed class AngelechyExecutor : RouteExecutor
    {
        private const int Problem = 17782288, Opposition = 86457955, Score = 13068112;
        private const int Endgame = 12845564, E4 = 80565021, Verdict = 48340269;
        private const int Disturbance = 54171327, Brilliant = 59062857;
        private const int Enlisted = 81797573, Seneschal = 86673403, Destrier = 55393975;
        private const int Castellan = 50284408, Bastion = 28904860, Shatranga = 42410161;
        private const int Hyperion = 63101468, ChaosAngel = 22850702, Kusanagi = 31114334;
        private const int Legatia = 15982593, AssaultDragon = 73218989;
        private const int Goods = 35726888, Terraforming = 73628505;
        private const int Impulse = 40366667, Purge = 97045737;

        private readonly HashSet<int> _started = new HashSet<int>();

        public AngelechyExecutor(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, _CardId.MulcharmyFuwalos, () => Duel.Player == 1 && Ready());
            AddExecutor(ExecutorType.Activate, _CardId.GhostOgreAndSnowRabbit, DefaultGhostOgreAndSnowRabbit);
            AddExecutor(ExecutorType.Activate, _CardId.LockBird, () => Duel.Player == 1 && Ready());
            AddExecutor(ExecutorType.Activate, Purge, () => Respond() && Ready());
            // Impulse from hand locks out our LIGHT monster effects for the duel.
            AddExecutor(ExecutorType.Activate, Hyperion, () => Ready() && Respond() && HasThreat());
            AddExecutor(ExecutorType.Activate, Impulse, () => Respond() && Ready()
                && (Card.Location == CardLocation.SpellZone || Placed(Castellan) && Pieces() >= 3 && !Body(Hyperion)));
            AddExecutor(ExecutorType.Activate, E4, () => Ready() && (Duel.Player == 1 || Card.Location != CardLocation.Hand));
            AddExecutor(ExecutorType.Activate, Verdict, UseVerdict);
            AddExecutor(ExecutorType.Activate, Disturbance, Disturb);
            AddExecutor(ExecutorType.Activate, Endgame, UseEndgame);

            AddExecutor(ExecutorType.Activate, Destrier, PieceEffect);
            AddExecutor(ExecutorType.Activate, Castellan, PieceEffect);
            AddExecutor(ExecutorType.Activate, Bastion, PieceEffect);
            AddExecutor(ExecutorType.Activate, Shatranga, PieceEffect);
            AddExecutor(ExecutorType.Activate, ChaosAngel, () => Ready() && EnemyBoard());
            AddExecutor(ExecutorType.Activate, Legatia, () => Ready() && Bot.Deck.Count > 0 && DefaultCheckWhetherBotCanDraw());
            AddExecutor(ExecutorType.Activate, AssaultDragon, () => Enemy.GetMonsterCount() > Bot.GetMonsterCount() + 1
                && Pieces() < 2);

            AddExecutor(ExecutorType.Activate, Goods, () => Ready() && CanSendSpell()
                && (Searchable(Disturbance) || (!Grave(Verdict) && Bot.HasInDeck(Verdict) && Field(Problem))));
            AddExecutor(ExecutorType.Activate, Problem, UseProblem);
            AddExecutor(ExecutorType.Activate, Score, () => Card.Location != CardLocation.Grave
                && Ready() && DefaultCheckWhetherBotCanSearch());
            AddExecutor(ExecutorType.Activate, Opposition, () => Card.Location != CardLocation.Grave
                && Ready() && Bot.HasInExtra(Seneschal));

            AddExecutor(ExecutorType.SpSummon, Kusanagi, () => Duel.Turn > 1 && Enemy.GetMonsterCount() > 0 && MakeWith(Destrier));
            AddExecutor(ExecutorType.SpSummon, ChaosAngel, () => HasThreat() && MakeWith(Bastion));
            AddExecutor(ExecutorType.SpSummon, Hyperion, () => MakeWith(Bastion));
            AddExecutor(ExecutorType.SpSummon, Legatia, () => MakeWith(Shatranga));
            AddExecutor(ExecutorType.SpSummon, AssaultDragon, () => MakeWith(Bastion));
            AddExecutor(ExecutorType.Activate, Enlisted, () => Ready() && Enemy.GetMonsters().Any(c =>
                (!c.IsFaceup() || !c.IsCode(Seneschal)) && Math.Abs(Column(c) - Column(Card)) == 1));
            AddExecutor(ExecutorType.Activate, Score, () => Card.Location == CardLocation.Grave && Ready() && BreakBoard());
            AddExecutor(ExecutorType.Activate, Brilliant, () => Ready() && BreakBoard()
                && (Card.Location != CardLocation.Grave || Hand(Disturbance) || Field(Problem)));
            AddExecutor(ExecutorType.Activate, Opposition, () => Card.Location == CardLocation.Grave
                && (Grave(Castellan) || Grave(Seneschal) || Grave(Bastion) || Grave(Enlisted)));

            // Four Continuous Spells leave one trap slot. The solo Opposition
            // line needs a second free slot to resolve e4 during the Draw Phase.
            AddExecutor(ExecutorType.SpellSet, Verdict, () => Pieces() > 0 && !Bot.HasInSpellZone(Verdict)
                && Bot.GetSpellCountWithoutField() < 5);
            AddExecutor(ExecutorType.SpellSet, E4, () => Bot.GetSpellCountWithoutField() <= 3 && DefaultSpellSet());
            AddExecutor(ExecutorType.SpellSet, Impulse, SpareSlot);
            AddExecutor(ExecutorType.SpellSet, Purge, SpareSlot);
            AddExecutor(ExecutorType.SpellSet, Disturbance, SpareSlot);
            AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (player == 0 && card != null && card.IsCode(Score, Opposition)
                && card.Location != CardLocation.Grave && card.Location != CardLocation.Removed)
                _started.Add(card.Id);
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            _started.Clear();
        }

        private bool SpareSlot()
        {
            return !Bot.HasInSpellZone(E4) && Bot.GetSpellCountWithoutField() < 4 && DefaultSpellSet();
        }

        private bool CanSendSpell()
        {
            return !DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Deck);
        }

        private static bool Piece(ClientCard c)
        {
            return c.IsFaceup() && c.IsCode(Enlisted, Seneschal, Bastion, Shatranga, Destrier, Castellan);
        }

        private int Pieces()
        {
            return Bot.GetSpells().Count(Piece);
        }

        private bool Placed(int id)
        {
            return Bot.HasInSpellZone(id, faceUp: true);
        }

        private bool Body(int id)
        {
            return Bot.HasInMonstersZone(id, faceUp: true);
        }

        private bool HasThreat()
        {
            return Enemy.GetMonsters().Any(c => !c.IsFaceup() || !c.IsCode(Seneschal)) || Enemy.GetSpellCount() > 0;
        }

        private bool MakeWith(int partner)
        {
            List<ClientCard> bodies = Bot.GetFaceupMonsters();
            ClientCard tuner = bodies.FirstOrDefault(c => c.IsCode(Enlisted) && c.HasType(CardType.Tuner));
            ClientCard other = bodies.FirstOrDefault(c => c.IsCode(partner));
            if (tuner == null || other == null || tuner.Level + other.Level != Card.Data.Level)
                return false;
            AI.SelectMaterials(new[] { tuner, other }, HintMsg.SynchroMaterial);
            return true;
        }

        // Re-evaluate the remaining half of the two-starter route after each
        // actual search. An attempted Score cannot search again after Ash.
        private int MissingStarter()
        {
            if (!Hand(Opposition) && !_started.Contains(Opposition) && Bot.HasInExtra(Seneschal))
                return Opposition;
            if (!Field(Problem) && !Hand(Problem) && !Body(Enlisted) && !Placed(Castellan)
                && Bot.Hand.Any(c => c.IsSpell() || c.IsTrap()))
                return Problem;
            if (!Hand(Endgame) && !Field(Endgame) && (Pieces() >= 2 || Field(Problem)))
                return Endgame;
            return !Hand(Verdict) && !Bot.HasInSpellZone(Verdict) ? Verdict : E4;
        }

        private int Placement(int source)
        {
            if (source == E4)
                return !Placed(Castellan) ? Castellan : Destrier;
            if (source == Verdict)
                return !Placed(Bastion) ? Bastion : Destrier;
            if (source == Opposition && !Body(Enlisted) && !Placed(Destrier)
                && !Bot.Hand.Any(c => c.IsSpell() || c.IsTrap()) && !Field(Problem))
                return Bastion;
            if (!Placed(Destrier) && !Placed(Castellan) && DefaultCheckWhetherBotCanSearch())
                return Destrier;
            return !Placed(Castellan) ? Castellan : Bastion;
        }

        private bool UseProblem()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Problem) && !Field(Endgame)
                    && Bot.Hand.Any(c => c != Card && (c.IsSpell() || c.IsTrap()));
            if (ActivateDescription == Util.GetStringId(Problem, 0))
                return Pieces() > 0;
            return Bot.HasInExtra(Enlisted) && !Body(Enlisted)
                && Bot.Hand.Any(c => c.IsSpell() || c.IsTrap());
        }

        private bool UseEndgame()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Hand || Card.IsFacedown())
                return !Field(Endgame) && !Field(Problem) && Pieces() > 0;
            return ActivateDescription == Util.GetStringId(Endgame, 4)
                || ActivateDescription == Util.GetStringId(Endgame, 5)
                || (Duel.Player == 1 && Duel.Phase == DuelPhase.Standby
                    && Bot.Deck.Count > 0 && DefaultCheckWhetherBotCanDraw());
        }

        private bool Disturb()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
                return DefaultCheckWhetherBotCanSearch() && Duel.CurrentChain.Count == 0
                    && (Duel.Player == 0 || !Hand(E4));
            return Respond() && Body(Enlisted) && Enemy.GetFaceupMonsters().Count > 0;
        }

        private bool UseVerdict()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.Grave)
            {
                if (Duel.CurrentChain.Count > 0)
                    return false;
                if (Placed(Bastion))
                    return Body(Destrier) && !Placed(Destrier) && Placed(Castellan);
                if (!Placed(Castellan) && Hand(Opposition) && !_started.Contains(Opposition))
                    return false;
                // Wait for the second half of Opposition + Problem before
                // sending Problem. On the first e4, free the EMZ instead.
                return (Field(Problem) && (Body(Enlisted) || Body(Destrier) || Placed(Castellan)))
                    || Hand(Disturbance) || (Placed(Castellan) && Hand(Brilliant));
            }
            if (!HasThreat())
                return false;
            int count = Pieces() + Bot.GetFaceupMonsters().Count(Piece)
                + Enemy.GetFaceupMonsters().Count(Piece) + Enemy.GetSpells().Count(Piece);
            if (count >= 5)
                return Enemy.GetMonsterCount() >= 2 || Respond() || Duel.Player == 0;
            ClientCard link = Duel.GetCurrentChainCard();
            return count > 0 && ((Respond() && link != null && link.IsFaceup()
                && (link.Location & CardLocation.Onfield) != 0) || (Duel.Player == 0 && Enemy.GetFaceupMonsters().Count > 0));
        }

        private bool BreakBoard()
        {
            return Duel.Player == 0 && HasThreat() && Pieces() > 0 && !Bot.HasInSpellZone(Verdict);
        }

        private static int Column(ClientCard card)
        {
            int seq = card.Sequence == 5 ? 1 : card.Sequence == 6 ? 3 : card.Sequence;
            return card.Controller == 0 ? seq : 4 - seq;
        }

        private bool PieceEffect()
        {
            if (!Ready())
                return false;
            if (Card.Location == CardLocation.SpellZone)
            {
                if (Card.IsCode(Shatranga) && (Grave(Verdict) || Grave(E4) || Grave(Disturbance)))
                    return true;
                if (Card.IsCode(Destrier, Shatranga))
                    return DefaultCheckWhetherBotCanSearch();
                return (Card.IsCode(Castellan) && CanSendSpell()) || (Card.IsCode(Bastion) && !Placed(Shatranga));
            }
            if (Card.IsCode(Bastion))
                return Enemy.GetMonsters().Concat(Enemy.GetSpells()).Any(c => (c.Location == CardLocation.MonsterZone
                    || c.Sequence < 5) && Column(c) == Column(Card));
            if (Card.IsCode(Destrier))
                return Enemy.GetMonsters().Any(c => Column(c) != Column(Card));
            return EnemyBoard();
        }

        // Seneschal changes sides before its mandatory trigger. The owner
        // of the resolving chain need not be the player choosing a Fairy.
        public override bool OnSelectYesNo(int desc)
        {
            if (desc == Util.GetStringId(Seneschal, 3))
                return !enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos)
                    && !enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
            return base.OnSelectYesNo(desc);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if ((cardId == Seneschal || cardId == Enlisted) && positions.Contains(CardPosition.FaceUpDefence))
                return CardPosition.FaceUpDefence;
            return base.OnSelectPosition(cardId, positions);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            ChainInfo link = Duel.GetCurrentSolvingChainInfo();
            if (link != null && hint == HintMsg.SpSummon && cards.All(c => c.Location == CardLocation.Extra))
            {
                if (link.IsActivateCode(Seneschal))
                    return Prefer(cards, min, max, Bastion, Shatranga, Destrier);
                if (link.IsActivateCode(Enlisted))
                    return Prefer(cards, min, max, Shatranga, Destrier, Bastion);
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        protected override IList<ClientCard> SelectRoute(int source, IList<ClientCard> cards,
            int min, int max, int hint, bool cancelable)
        {
            if (hint == HintMsg.Remove || hint == HintMsg.Disable || hint == HintMsg.Destroy)
            {
                if (source == Hyperion && cards.All(c => c.Location == CardLocation.Grave || c.Location == CardLocation.Hand))
                    return Prefer(cards, min, max, Enlisted, Bastion, Destrier);
                if (source == Verdict && Duel.SolvingChainIndex >= 2 && min <= 1 && max >= 1)
                {
                    ChainInfo prior = Duel.CurrentChainInfo[Duel.SolvingChainIndex - 2];
                    if (prior.ActivatePlayer == 1 && cards.Contains(prior.RelatedCard))
                        return new[] { prior.RelatedCard };
                }
                if (source == Destrier || source == Bastion || source == Shatranga || source == Castellan
                    || source == Enlisted || source == ChaosAngel || source == Hyperion || source == Verdict || source == Legatia)
                {
                    // The gifted Seneschal supplies Verdict's fifth piece.
                    var others = cards.Where(c => c.Controller == 1 && (!c.IsFaceup() || !c.IsCode(Seneschal))).ToList();
                    return Threat(others, min, max) ?? Threat(cards, min, max);
                }
            }
            if (hint == HintMsg.AddToHand)
            {
                if (source == Terraforming)
                    return Prefer(cards, min, max, Hand(Problem) || Field(Problem) ? Endgame : Problem, Problem);
                if (source == Score || source == Disturbance)
                    return Prefer(cards, min, max, MissingStarter(), Verdict, Endgame, Problem, E4, Opposition);
                if (source == Destrier)
                {
                    int first = !_started.Contains(Score) && !Hand(Score) ? Score : MissingStarter();
                    return Prefer(cards, min, max, first, MissingStarter(), Endgame, Brilliant);
                }
                if (source == Shatranga)
                {
                    if (!DefaultCheckWhetherBotCanSearch())
                        return Prefer(cards.Where(c => c.Location == CardLocation.Grave).ToList(),
                            min, max, Verdict, E4, Disturbance);
                    bool opening = !Hand(E4) && !Body(Enlisted) && !Field(Endgame)
                        && (!Placed(Castellan) || (Duel.Player == 1 && Duel.Turn == 1));
                    return Prefer(cards, min, max, opening ? E4 : Verdict, Verdict, E4, Disturbance);
                }
            }
            if (source == Opposition)
            {
                if (hint == HintMsg.Select)
                    return Prefer(cards, min, max, Seneschal, Placement(source), Bastion, Castellan, Destrier);
                if (hint == HintMsg.SpSummon)
                    return Prefer(cards, min, max, Seneschal);
                if (hint == HintMsg.ToDeck)
                {
                    List<ClientCard> recover = cards.Where(c => c.Controller == 0 && (c.IsMonster() || c.Location == CardLocation.Removed))
                        .Distinct().OrderByDescending(c => c.IsMonster()).Take(max).ToList();
                    if (recover.Count >= Math.Max(1, min))
                        return recover;
                }
            }
            if (source == Problem && cards.All(c => c.Location == CardLocation.Hand))
                return Prefer(cards, min, max, Disturbance, Verdict, Impulse, Purge, Brilliant, Goods, E4, Score, Problem, Opposition);
            if (hint == HintMsg.ToGrave)
            {
                if (source == Goods)
                    return Prefer(cards, min, max, DefaultCheckWhetherBotCanSearch() ? Disturbance : Verdict, Verdict, Brilliant);
                if (source == Castellan)
                    return Prefer(cards, min, max, Grave(Verdict) && DefaultCheckWhetherBotCanSearch()
                        ? Disturbance : Verdict, Verdict, Disturbance, Brilliant);
                if (source == Verdict || source == Brilliant)
                {
                    if (Body(Destrier) && Duel.Player == 1)
                    {
                        ClientCard body = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(Destrier)
                            && c.Location == CardLocation.MonsterZone);
                        if (body != null && min <= 1 && max >= 1)
                            return new[] { body };
                    }
                    return Prefer(cards, min, max, Problem, Disturbance, Brilliant, Score, E4);
                }
            }
            if (hint == HintMsg.ToDeck && (source == Score || source == Brilliant || source == Problem))
                return Prefer(cards, min, max, Enemy.GetMonsterCount() > 0 ? Shatranga : Bastion, Destrier, Shatranga, Bastion);
            if (hint == HintMsg.ToField)
            {
                if (source == E4 && cards.Any(c => c.IsCode(Problem, Endgame)))
                    return Prefer(cards, min, max, Pieces() >= 2 ? Endgame : Problem, Problem, Endgame);
                if (source == Bastion)
                    return Prefer(cards, min, max, Shatranga);
                if (source == Problem || source == Verdict || source == E4)
                    return Prefer(cards, min, max, Placement(source), Destrier, Castellan, Bastion, Shatranga);
            }
            if (hint == HintMsg.SpSummon)
            {
                if (source == E4)
                    return Prefer(cards, min, max, Placed(Castellan) ? Enlisted : Destrier, Enlisted, Destrier);
                if (source == Problem)
                    return Prefer(cards, min, max, Enlisted);
                if (source == Endgame || source == Brilliant)
                    return Prefer(cards, min, max, Shatranga, Destrier, Enlisted, Bastion);
            }
            if (source == Disturbance && hint == HintMsg.Control)
                return Prefer(cards, min, max, Enlisted, Bastion);
            return null;
        }

        public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
        {
            if (player == 1 && location == CardLocation.MonsterZone && Field(Endgame))
            {
                // Endgame lets us place opposing summons in a column a live
                // piece can banish on our next turn.
                foreach (ClientCard piece in Bot.GetFaceupMonsters().Where(c => !c.IsDisabled()))
                {
                    for (int seq = 0; seq < 5; seq++)
                    {
                        int distance = Math.Abs(Column(piece) - (4 - seq));
                        if ((available & (1 << seq)) != 0 && ((piece.IsCode(Bastion) && distance == 0)
                            || (piece.IsCode(Castellan, Enlisted) && distance == 1)))
                            return 1 << seq;
                    }
                }
            }
            if (location == CardLocation.MonsterZone && player == 0)
            {
                if (cardId == Hyperion && (available & Zones.ExtraMonsterZones) != 0)
                    return (available & Zones.z5) != 0 ? Zones.z5 : Zones.z6;
                foreach (ClientCard target in Enemy.GetMonsters().OrderByDescending(c => c.IsFaceup() ? c.Attack : 0))
                {
                    for (int seq = 0; seq < 5; seq++)
                    {
                        int distance = Math.Abs(seq - Column(target));
                        if ((available & (1 << seq)) != 0 && ((cardId == Bastion && distance == 0)
                            || (cardId == Destrier && distance > 0)
                            || ((cardId == Castellan || cardId == Enlisted) && distance == 1)))
                            return 1 << seq;
                    }
                }
            }
            return base.OnSelectPlace(cardId, player, location, available);
        }
    }
}
