using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Ruleset : Entity
    {
        public string Rules { get; private set; }
        public Dictionary<string, List<string>> Script { get; private set; }

        private List<string> selectedPieces;
        public string ObjectivePiece { get; private set; }

        public Ruleset()
        {
            Name = Naming.Unique(Game1.GameWorld, Naming.Kind.Thing, this, Game1.GameWorld.rnd);

            selectedPieces = new List<string>();

            string[] objectives = { "capture your opponent's pieces", "arrange your pieces in a specific pattern", "remove all of their opponent's pieces", "roll the highest number", "build the tallest structure", "control the board", "assemble a specific combination of pieces", "be the last player with pieces remaining", "dominate the most territories", "collect the most resources" };
            string[] setupModes = { Loc.En("game_system.place_all_pieces_on_the_board"), Loc.En("game_system.distribute_pieces_among_players"), Loc.En("game_system.give_each_player_an_equal_number"), Loc.En("game_system.arrange_pieces_in_a_circle"), Loc.En("game_system.scatter_pieces_randomly"), Loc.En("game_system.place_pieces_in_a_grid"), Loc.En("game_system.create_a_central_pool_of_pieces"), Loc.En("game_system.divide_the_pieces_into_territories"), Loc.En("game_system.place_pieces_in_alternating_turns"), Loc.En("game_system.assign_pieces_based_on_a_roll"), Loc.En("game_system.shuffle_and_deal_pieces_randomly"), Loc.En("game_system.line_up_pieces_in_rows"), Loc.En("game_system.assign_pieces_according_to_color"), Loc.En("game_system.group_pieces_by_type"), Loc.En("game_system.set_pieces_at_random_positions"), Loc.En("game_system.arrange_pieces_based_on_player_choice"), Loc.En("game_system.place_pieces_in_secret_locations"), Loc.En("game_system.build_initial_structures_with_pieces"), Loc.En("game_system.place_pieces_in_a_spiral_pattern") };
            string[] turnOrders = { Loc.En("game_system.goes_clockwise_based_on_the_player"), Loc.En("game_system.goes_counterclockwise_based_on_the_player"), Loc.En("game_system.goes_clockwise_based_on_the_player_2"), Loc.En("game_system.is_decided_randomly"), Loc.En("game_system.starts_with_the_player_with_the"), Loc.En("game_system.starts_with_the_player_with_the_2"), Loc.En("game_system.is_clockwise_starting_with_the_youngest"), Loc.En("game_system.is_clockwise_starting_with_the_oldest"), Loc.En("game_system.is_based_on_the_opinion_of") };
            string[] masterActions = { Loc.En("game_system.place_a_piece"), Loc.En("game_system.move_a_piece"), Loc.En("game_system.remove_a_piece"), Loc.En("game_system.trade_a_piece"), Loc.En("game_system.roll_a_die"), Loc.En("game_system.flip_a_piece"), Loc.En("game_system.exchange_a_piece"), Loc.En("game_system.hide_a_piece"), Loc.En("game_system.steal_a_piece"), Loc.En("game_system.gain_a_piece") };
            string[] reactions = { Loc.En("game_system.must_skip_their_next_turn"), Loc.En("game_system.lose_a_piece"), Loc.En("game_system.swap_pieces_with_an_opponent"), Loc.En("game_system.remove_an_opponent_s_piece"), Loc.En("game_system.draw_a_new_piece"), Loc.En("game_system.forfeit_their_next_move") };
            string[] pieceTypes = { "Stone", Loc.En("game_system.crystal"), Loc.En("game_system.2_sided_die"), Loc.En("game_system.4_sided_die"), Loc.En("game_system.6_sided_die"), Loc.En("game_system.8_sided_die"), Loc.En("game_system.10_sided_die"), Loc.En("game_system.12_sided_die"), Loc.En("game_system.20_sided_die") };

            string CreateNewPiece()
            {
                string newPiece = $"{Game1.Capitalize(Game1.Colors[Game1.GameWorld.rnd.Next(Game1.Colors.Count)])} {Game1.Capitalize(pieceTypes[Game1.GameWorld.rnd.Next(pieceTypes.Length)])}";
                selectedPieces.Add(newPiece);
                return newPiece;
            }

            string GetOrCreatePiece()
            {
                if (selectedPieces.Count == 0 || Game1.GameWorld.rnd.NextDouble() < 0.5)
                {
                    return CreateNewPiece();
                }
                else
                {
                    return selectedPieces[Game1.GameWorld.rnd.Next(selectedPieces.Count)];
                }
            }

            string selectedObjective = objectives[Game1.GameWorld.rnd.Next(objectives.Length)];
            ObjectivePiece = CreateNewPiece();

            List<string> objectiveActions = new List<string>();
            switch (selectedObjective)
            {
                case "capture your opponent's pieces":
                    objectiveActions.Add(Loc.En("game_system.capture_an_opponent_s", ("objectivePiece", ObjectivePiece)));
                    objectiveActions.Add(Loc.En("game_system.defend_their", ("objectivePiece", ObjectivePiece)));
                    break;
                case "arrange your pieces in a specific pattern":
                    objectiveActions.Add(Loc.En("game_system.place_a_in_the_pattern", ("objectivePiece", ObjectivePiece)));
                    objectiveActions.Add(Loc.En("game_system.move_a_to_form_the_pattern", ("objectivePiece", ObjectivePiece)));
                    break;
                case "remove all of their opponent's pieces":
                    objectiveActions.Add(Loc.En("game_system.remove_an_opponent_s", ("objectivePiece", ObjectivePiece)));
                    objectiveActions.Add(Loc.En("game_system.replace_an_opponent_s_with_their", ("objectivePiece", ObjectivePiece), ("getOrCreatePiece", GetOrCreatePiece())));
                    break;
                case "roll the highest number":
                    objectiveActions.Add($"roll a {ObjectivePiece}");
                    objectiveActions.Add($"reroll a {ObjectivePiece}");
                    break;
                case "build the tallest structure":
                    objectiveActions.Add($"stack a {ObjectivePiece}");
                    objectiveActions.Add(Loc.En("game_system.stabilize_a_in_the_structure", ("objectivePiece", ObjectivePiece)));
                    break;
                case "control the board":
                    objectiveActions.Add(Loc.En("game_system.place_a_to_control_an_area", ("objectivePiece", ObjectivePiece)));
                    objectiveActions.Add(Loc.En("game_system.move_a_to_gain_control", ("objectivePiece", ObjectivePiece)));
                    break;
                case "assemble a specific combination of pieces":
                    objectiveActions.Add($"collect a {ObjectivePiece}");
                    objectiveActions.Add(Loc.En("game_system.combine_a_with_a", ("objectivePiece", ObjectivePiece), ("getOrCreatePiece", GetOrCreatePiece())));
                    break;
                case "be the last player with pieces remaining":
                    objectiveActions.Add(Loc.En("game_system.eliminate_an_opponent_s", ("objectivePiece", ObjectivePiece)));
                    objectiveActions.Add(Loc.En("game_system.protect_their", ("objectivePiece", ObjectivePiece)));
                    break;
                case "dominate the most territories":
                    objectiveActions.Add(Loc.En("game_system.claim_a_territory_with_a", ("objectivePiece", ObjectivePiece)));
                    objectiveActions.Add(Loc.En("game_system.fortify_a_territory_with_a", ("objectivePiece", ObjectivePiece)));
                    break;
                case "collect the most resources":
                    objectiveActions.Add(Loc.En("game_system.harvest_resources_based_on_the_represented", ("objectivePiece", ObjectivePiece)));
                    objectiveActions.Add(Loc.En("game_system.trade_resources_based_on_the_represented", ("objectivePiece", ObjectivePiece)));
                    break;
            }

            if (Game1.GameWorld.rnd.NextDouble() < 0.8)
            {
                objectiveActions.Add(Loc.En("game_system.roll_a_die"));
            }

            List<string> selectedActions = objectiveActions
                .Concat(masterActions.OrderBy(x => Game1.GameWorld.rnd.Next()).Take(Game1.GameWorld.rnd.Next(3, 7 - objectiveActions.Count)))
                .ToList();

            // Ensure no duplicates in selectedActions
            selectedActions = selectedActions.Distinct().ToList();

            List<string> selectedSetup = new List<string>();
            int setupSteps = Game1.GameWorld.rnd.Next(2, 5);
            for (int i = 0; i < setupSteps; i++)
            {
                string setupStep = setupModes[Game1.GameWorld.rnd.Next(setupModes.Length)];
                selectedSetup.Add(setupStep.Replace("pieces", Game1.Capitalize(GetOrCreatePiece() + "s")));
            }

            string selectedTurnOrder = turnOrders[Game1.GameWorld.rnd.Next(turnOrders.Length)];

            int numReactions = Game1.GameWorld.rnd.Next(2, 5);
            Dictionary<string, string> selectedReactions = new Dictionary<string, string>();
            int maxAttempts = 10; // To avoid infinite loops

            for (int i = 0; i < numReactions; i++)
            {
                string selectedReaction;
                do
                {
                    selectedReaction = reactions[Game1.GameWorld.rnd.Next(reactions.Length)];
                } while (selectedReaction.Contains("gain a bonus action") || selectedReaction.Contains("gain an extra turn"));

                string triggerAction;
                int attempts = 0;

                do
                {
                    triggerAction = selectedActions[Game1.GameWorld.rnd.Next(selectedActions.Count)];
                    attempts++;
                }
                while (selectedReactions.ContainsKey(triggerAction) && attempts < maxAttempts);

                if (!selectedReactions.ContainsKey(triggerAction))
                {
                    selectedReactions.Add(triggerAction, $"they {selectedReaction}");
                }
            }

            Script = new Dictionary<string, List<string>>
        {
            { Loc.En("realm_creator.objective"), new List<string> { selectedObjective.Replace("pieces", Game1.Capitalize(ObjectivePiece + "s")) } },
            { Loc.En("game_system.setup"), selectedSetup.Select(s => s.Replace("pieces", ObjectivePiece + "s")).ToList() },
            { "TurnOrder", new List<string> { selectedTurnOrder } },
            { Loc.En("game_system.actions"), selectedActions.Select(a => $"they {a.Replace("piece", ObjectivePiece)}").ToList() },
            { Loc.En("game_system.reactions"), selectedReactions.Select(kvp => Loc.En("game_system.when_they", ("key", kvp.Key), ("kvp", kvp.Value))).ToList() }
        };

            Rules = (Loc.En("game_system.the_objective_of_is_to", ("T", Name), ("first", Script["Objective"].First())) + " ") +
                    (Loc.En("game_system.to_set_up_the_game", ("formatAndList", Game1.FormatAndList(Script["Setup"]))) + " ") +
                    (Loc.En("game_system.turn_order", ("first", Script["TurnOrder"].First())) + " ") +
                    (Loc.En("game_system.on_their_turn_a_player_can", ("formatOrList", Game1.FormatOrList(Script["Actions"].Select(a => a.Replace("they ", "")).ToList()))) + " ") +
                    $"{Game1.FormatAndList(Script[Loc.En("game_system.reactions")])}.";
        }
    }


    [Serializable]
    public class Boardgame : Entity
    {
        public Ruleset GameRules { get; private set; }
        public int CurrentTurn { get; private set; }
        public int MaxTurns { get; private set; }
        public List<string> playerNames;
        public List<string> randomizedPlayerOrder;
        public Dictionary<string, int> playerPoints;

        public EntityList<Architect> Players = new EntityList<Architect>();

        public bool SetupComplete = false;

        public Boardgame(Ruleset rules, EntityList<Architect> players, int rounds)
        {
            GameRules = rules;
            playerNames = players.Select(p => p.Name).ToList();
            CurrentTurn = 0;
            MaxTurns = players.Count() * rounds;
            playerPoints = playerNames.ToDictionary(name => name, name => 0);
            randomizedPlayerOrder = playerNames.OrderBy(x => Game1.GameWorld.rnd.Next()).ToList(); // the world's seeded random

            Name = rules.Name;

            Players.AddRange(players);
        }

        public string SimulateGame()
        {
            StringBuilder gameNarrative = new StringBuilder();

            if (CurrentTurn == 0)
            {
                Setup(gameNarrative);
            }

            while (CurrentTurn < MaxTurns)
            {
                SimulateTurn(gameNarrative);
            }

            // Replace "dies" with "dice" in the entire narrative before returning
            gameNarrative.Replace("dies", "dice");
            return gameNarrative.ToString();
        }

        public string SimulateTurn(StringBuilder narrative)
        {
            int playerIndex = CurrentTurn % randomizedPlayerOrder.Count;
            string player = randomizedPlayerOrder[playerIndex];

            StringBuilder turnNarrative = new StringBuilder();

            var selectedAction = GameRules.Script[Loc.En("game_system.actions")][Game1.GameWorld.rnd.Next(GameRules.Script[Loc.En("game_system.actions")].Count)];
            turnNarrative.Append((Loc.En("game_system.on_s_turn", ("player", player), ("selectedAction", selectedAction)) + " "));

            // Handle Reactions
            HandleReactions(turnNarrative, selectedAction);

            // Handle scoring or other game logic
            if (selectedAction.Contains(GameRules.ObjectivePiece))
            {
                playerPoints[player]++;
            }

            CurrentTurn++;

            if (CurrentTurn >= MaxTurns)
            {
                var winner = playerPoints.OrderByDescending(kvp => kvp.Value).First().Key;
                turnNarrative.Append(Loc.En("game_system.the_game_has_concluded_the_winner", ("winner", winner)));
            }

            // Append the turn's narrative to the overall narrative
            narrative.Append(turnNarrative.ToString());

            // Return the turn's narrative as a string
            turnNarrative.Replace("dies", "dice");
            return turnNarrative.ToString();
        }


        private void HandleReactions(StringBuilder narrative, string action)
        {
            foreach (var reaction in GameRules.Script[Loc.En("game_system.reactions")])
            {
                var triggerAction = reaction.Split(',')[0].Replace("When they ", "").Trim();
                if (action.Contains(triggerAction))
                {
                    string reactionEffect = reaction.Split(',')[1].Trim();
                    narrative.Append((Loc.En("game_system.as_a_result", ("reactionEffect", reactionEffect)) + " "));
                }
            }
        }

        private string Setup(StringBuilder setupLog)
        {
            StringBuilder setupNarrative = new StringBuilder();

            string challenger = playerNames[0];
            string gameName = this.GameRules.Name;
            setupNarrative.Append((Loc.En("game_system.challenges_to_a_game_of", ("challenger", challenger), ("formatAndList", Game1.FormatAndList(playerNames.Skip(1).ToList())), ("gameName", gameName)) + " "));

            setupNarrative.Append($"{string.Join(" and ", playerNames)} ");
            setupNarrative.Append($"{Game1.FormatAndList(GameRules.Script[Loc.En("game_system.setup")])}. ");

            // Append the setup's narrative to the overall log
            setupLog.Append(setupNarrative.ToString());

            SetupComplete = true;

            // Return the setup's narrative as a string
            return setupNarrative.ToString();
        }
    }
}
