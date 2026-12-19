using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using YGOSharp.OCGWrapper.Enums;

namespace Skynet.Game.AI.Strategy
{
    // The original one-decision experiment and the separate route format are opt-in.
    internal sealed partial class SkyStrikerLab
    {
        private const string Format = "sky-pair-v1";
        private const string Source = "heuristic-v1";
        private const int Raye = 26077387, Linkage = 9726840;
        private readonly Duel _duel;
        private readonly string _mode;
        private readonly Model _model;
        private bool _used;
        private int _responses;
        private string _end;
        internal string Version { get { return _model == null ? Source : _model.Version; } }
        private ClientField Bot { get { return _duel.Fields[0]; } }
        private ClientField Enemy { get { return _duel.Fields[1]; } }

        [DataContract]
        private sealed class Model
        {
            [DataMember(Name = "format", IsRequired = true)] public string Format { get; set; }
            [DataMember(Name = "policy", IsRequired = true)] public string Policy { get; set; }
            [DataMember(Name = "source", IsRequired = true)] public string Source { get; set; }
            [DataMember(Name = "deck", IsRequired = true)] public string Deck { get; set; }
            [DataMember(Name = "version", IsRequired = true)] public string Version { get; set; }
            [DataMember(Name = "weights", IsRequired = true)] public Dictionary<string, int> Weights { get; set; }
        }

        private SkyStrikerLab(Duel duel, string mode, Model model)
        {
            _duel = duel;
            _mode = mode;
            _model = model;
        }

        internal static SkyStrikerLab Create(GameClient game, Duel duel)
        {
            string mode = game.SkyLab ?? "";
            bool frozen = !string.IsNullOrWhiteSpace(game.SkyModel);
            if (mode == "" && !frozen) return null;
            if (!string.Equals(game.Agent, "skynet", StringComparison.OrdinalIgnoreCase) ||
                game.PolicyTraining || !string.IsNullOrWhiteSpace(game.PolicyModel) ||
                (mode != "" && mode != "reference" && mode != "alternative" && mode != "measure" &&
                    !Regex.IsMatch(mode, @"\Aroute(-[0-9a-f]{24}\.(?:[1-9]|1[0-5])){0,12}\z")) ||
                (frozen && mode != "" && mode != "measure" && mode != "route"))
                throw new ArgumentException("Use SkyLab separately from expert, general training and general model options.");
            Model model = frozen ? ReadModel(game.SkyModel, game.DeckFile) : null;
            if (model != null && mode != "" && (mode == "route") != (model.Format == RouteFormat))
                throw new ArgumentException("SkyLab mode and model disagree.");
            return new SkyStrikerLab(duel, mode, model);
        }

        private static string Digest(string value)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }

        private static Model ReadModel(string path, string deckPath)
        {
            Model model;
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length > 1048576) throw new InvalidDataException("SkyModel exceeds 1 MiB.");
                var settings = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true };
                model = (Model)new DataContractJsonSerializer(typeof(Model), settings).ReadObject(stream);
            }
            if (model == null || (model.Format != Format && model.Format != RouteFormat) || model.Source != Source ||
                model.Policy != SkynetLearningSession.PolicyRevision || model.Weights == null ||
                model.Weights.Count == 0 || model.Weights.Count > 4096)
                throw new InvalidDataException("Incompatible SkyModel.");
            var cards = File.ReadLines(deckPath).Select(line => line.Trim()).SkipWhile(line => line != "#main")
                .TakeWhile(line => line != "!side").Where(line => Regex.IsMatch(line, "^[0-9]{1,9}$"))
                .OrderBy(line => line, StringComparer.Ordinal);
            if (model.Deck != Digest(string.Join(",", cards)))
                throw new InvalidDataException("SkyModel requires the same main and extra deck contents.");
            var canonical = new StringBuilder(model.Format + "|" + model.Policy + "|" + Source + "|" + model.Deck);
            foreach (var entry in model.Weights.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (!Regex.IsMatch(entry.Key, @"\A[A-Za-z0-9._:-]{1,96}\z") || entry.Value < -2000 || entry.Value > 2000)
                    throw new InvalidDataException("Invalid SkyModel weight.");
                canonical.Append("|").Append(entry.Key).Append("=").Append(entry.Value.ToString(CultureInfo.InvariantCulture));
            }
            if (model.Version != Digest(canonical.ToString())) throw new InvalidDataException("SkyModel identity mismatch.");
            return model;
        }

        internal void Begin(bool active)
        {
            if (!active) throw new InvalidDataException("SkyLab requires a tracked Sky Striker deck with Raye and Linkage.");
            if (Routes) StartRoute();
            _used = false;
            _end = null;
            _responses = 0;
            if (_mode != "")
                Logger.WriteLine("SKYLAB_BEGIN " + (Routes ? RouteFormat : Format) + " " + SkynetLearningSession.PolicyRevision + " " +
                    Version + " " + _mode);
        }

        private string Snapshot()
        {
            return string.Join(",", new[] { Bot.LifePoints, Enemy.LifePoints, Bot.Hand.Count,
                Bot.GetMonsterCount(), Bot.GetSpellCount(), Enemy.GetMonsterCount(), Enemy.GetSpellCount(),
                Bot.GetGraveyardSpells().Count, _responses });
        }

        private string Context()
        {
            int biggest = Enemy.GetMonsters().Where(m => m.IsFaceup()).Select(m => m.GetDefensePower()).DefaultIfEmpty(0).Max();
            return string.Join(".", new[] {
                biggest >= 1500 ? "wall" : Enemy.GetMonsterCount() > 0 ? "body" : "clear",
                Enemy.GetSpellCount() > 0 ? "back" : "bare",
                Bot.HasInHand(Raye) ? "raye" : Bot.HasInHand(Linkage) ? "link" : "other",
                Bot.GetGraveyardSpells().Count >= 3 ? "three" : "low",
                _responses > 0 ? "reply" : "quiet"
            });
        }

        private static string ActionKey(LegalAction a)
        {
            if (a.Type == ExecutorType.GoToBattlePhase) return "Battle";
            if (a.Card == null || a.Card.Controller != 0 || a.Card.Id <= 0 ||
                (a.Type != ExecutorType.Activate && a.Type != ExecutorType.Summon &&
                 a.Type != ExecutorType.SpSummon && a.Type != ExecutorType.SpellSet)) return null;
            return a.Type + "." + a.Card.Id + "." + a.Description;
        }

        private string PublicKey()
        {
            // No deck order, opposing hand or face-down identities.
            var board = Bot.GetMonsters().Concat(Bot.GetSpells()).Concat(Enemy.GetMonsters()).Concat(Enemy.GetSpells());
            return Digest(Snapshot() + "|" + string.Join(",", Bot.Hand.Select(c => c.Id).OrderBy(id => id)) +
                "|" + string.Join(",", board.Select(c => c.Controller + ":" + c.Location + ":" + c.Sequence +
                ":" + c.Position + ":" + (c.Controller == 1 && !c.IsFaceup() ? "?" :
                c.Id + ":" + c.Attack + ":" + c.Defense + ":" + c.IsDisabled()))));
        }

        private int Value(string key, string context)
        {
            int value;
            _model.Weights.TryGetValue(key, out value);
            foreach (string flag in context.Split('.'))
            {
                int bonus;
                if (_model.Weights.TryGetValue(key + ":" + flag, out bonus)) value += bonus;
            }
            return value;
        }

        internal int Select(IList<LegalAction> actions, IList<double> scores, int chosen)
        {
            if (Routes) return RouteAction(actions, scores, chosen);
            if (_used || _duel.Turn != 2 || _duel.Player != 0 || _duel.Phase != DuelPhase.Main1 ||
                _duel.CurrentChain.Count != 0 || actions.Count < 2 || scores[chosen] < 10) return chosen;
            string first = ActionKey(actions[chosen]);
            if (first == null) return chosen;
            int second = -1;
            for (int i = 0; i < actions.Count; i++)
            {
                if (scores[i] < 10 || scores[chosen] - scores[i] > 35 || second >= 0 && scores[i] <= scores[second]) continue;
                string key = ActionKey(actions[i]);
                if (key != null && key != first) second = i;
            }
            if (second < 0) return chosen;
            _used = true;
            string other = ActionKey(actions[second]);
            string context = Context();
            bool change = _mode == "alternative" || (_model != null &&
                Value(other, context) - Value(first, context) > 60 + 3 * (scores[chosen] - scores[second]));
            if (_mode != "")
                Logger.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "SKYLAB_CHOICE {0} {1} {2} {3:R} {4:R} {5} {6} {7}", first, other, context,
                    scores[chosen], scores[second], change ? 1 : 0, Snapshot(), PublicKey()));
            return change ? second : chosen;
        }

        internal void ObserveResponse()
        {
            if (_duel.Turn == 2 && _duel.Player == 0)
            {
                _responses++;
                Event("Response");
            }
        }

        internal void TurnBoundary()
        {
            if (_duel.Turn == 3 && _mode != "") _end = Snapshot();
        }

        internal void Finish(int result)
        {
            if (_mode != "")
                Logger.WriteLine("SKYLAB_END " + result + " " + _duel.Turn + " " + (_end ?? Snapshot()));
        }
    }
}
