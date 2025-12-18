using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DarkDomain
{
    class GameState
    {
        public int Year { get; set; } = 1;
        public int MaxYears { get; set; } = 20;
        public int Population { get; set; } = 100;
        public int Slaves { get; set; } = 20;
        public int Soldiers { get; set; } = 10;
        public int Land { get; set; } = 1000;
        public int Grain { get; set; } = 2800;
        public int Mana { get; set; } = 50;
        public int Crystals { get; set; } = 3;
        public Random Rnd { get; } = new Random();

        public int GetResource(string name) => name.ToLower() switch
        {
            "population" => Population,
            "slaves" => Slaves,
            "soldiers" => Soldiers,
            "land" => Land,
            "grain" => Grain,
            "mana" => Mana,
            "crystals" => Crystals,
            _ => 0
        };

        public void ModifyResource(string name, int amount)
        {
            switch (name.ToLower())
            {
                case "population": Population = Math.Max(0, Population + amount); break;
                case "slaves": Slaves = Math.Max(0, Slaves + amount); break;
                case "soldiers": Soldiers = Math.Max(0, Soldiers + amount); break;
                case "land": Land = Math.Max(0, Land + amount); break;
                case "grain": Grain = Math.Max(0, Grain + amount); break;
                case "mana": Mana = Math.Max(0, Mana + amount); break;
                case "crystals": Crystals = Math.Max(0, Crystals + amount); break;
            }
        }
    }

    class EventEffect
    {
        public string Resource { get; set; }
        public int Amount { get; set; } = 0;
        public int? AmountMin { get; set; }
        public int? AmountMax { get; set; }
    }

    class EventCondition
    {
        public string Resource { get; set; }
        public int? GreaterThan { get; set; }
        public int? LessThan { get; set; }
        public int? EqualTo { get; set; }
        public int? YearAtLeast { get; set; }
        public int? YearAtMost { get; set; }
    }

    class GameEvent
    {
        public string Name { get; set; }
        public double Chance { get; set; } = 0.0;
        public string Message { get; set; }
        public EventEffect[] Effects { get; set; }
        public EventCondition[] Conditions { get; set; }
        public int Priority { get; set; } = 0;
    }

    class EventSystem
    {
        public List<GameEvent> Events { get; private set; } = new List<GameEvent>();
        private readonly GameState state;

        public EventSystem(GameState s) => state = s;

        public void LoadFromFile(string path)
        {
            if (!File.Exists(path))
            {
                Console.WriteLine($"Warning: events file '{path}' not found. No events loaded.");
                return;
            }
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            string json = File.ReadAllText(path);
            var evts = JsonSerializer.Deserialize<List<GameEvent>>(json, opts);
            if (evts != null)
            {
                evts.Sort((a, b) => b.Priority.CompareTo(a.Priority));
                Events = evts;
                Console.WriteLine($"Loading {Events.Count} events from {path}.");
            }
        }

        private bool CheckConditions(GameEvent e)
        {
            if (e.Conditions == null) return true;
            foreach (var c in e.Conditions)
            {
                if (c.Resource != null)
                {
                    int val = state.GetResource(c.Resource);
                    if (c.GreaterThan.HasValue && !(val > c.GreaterThan.Value)) return false;
                    if (c.LessThan.HasValue && !(val < c.LessThan.Value)) return false;
                    if (c.EqualTo.HasValue && !(val == c.EqualTo.Value)) return false;
                }
                if (c.YearAtLeast.HasValue && !(state.Year >= c.YearAtLeast.Value)) return false;
                if (c.YearAtMost.HasValue && !(state.Year <= c.YearAtMost.Value)) return false;
            }
            return true;
        }

        private int ResolveAmount(EventEffect eff)
        {
            if (eff.AmountMin.HasValue || eff.AmountMax.HasValue)
            {
                int min = eff.AmountMin ?? eff.AmountMax ?? eff.Amount;
                int max = eff.AmountMax ?? eff.AmountMin ?? eff.Amount;
                if (min > max) (min, max) = (max, min);
                return state.Rnd.Next(min, max + 1);
            }
            return eff.Amount;
        }

        public void RunEvents()
        {
            foreach (var e in Events)
            {
                if (state.Rnd.NextDouble() > e.Chance) continue;
                if (!CheckConditions(e)) continue;

                Console.WriteLine($"\nEVENT: {e.Name}");
                if (!string.IsNullOrEmpty(e.Message)) Console.WriteLine(e.Message);

                bool isRaid = e.Name.ToLower().Contains("raid") || e.Name.ToLower().Contains("attack") || e.Name.ToLower().Contains("dragon");
                int soldierCount = state.Soldiers;

                foreach (var eff in e.Effects)
                {
                    int amount = ResolveAmount(eff);
                    if (isRaid && amount < 0 && (eff.Resource.ToLower() == "grain" || eff.Resource.ToLower() == "population" || eff.Resource.ToLower() == "soldiers"))
                    {
                        double mitigationPercent = Math.Min(0.5, soldierCount * 0.01);
                        int mitigated = (int)Math.Round(amount * (1.0 - mitigationPercent));
                        Console.WriteLine($"  (Soldiers mitigated effect from {amount} to {mitigated})");
                        amount = mitigated;
                    }
                    state.ModifyResource(eff.Resource, amount);
                    Console.WriteLine($"  {eff.Resource} {(amount >= 0 ? "+" : "")}{amount}");
                }
            }
        }
    }

    class Game
    {
        GameState s = new GameState();
        EventSystem eventSystem;

        public Game()
        {
            eventSystem = new EventSystem(s);
            eventSystem.LoadFromFile("events.json");
        }

        public void Run()
        {
            string titleAscii = @"
 ______   _______  _______  _          ______   _______  _______  _______ _________ _       
(  __  \ (  ___  )(  ____ )| \    /\  (  __  \ (  ___  )(       )(  ___  )\__   __/( (    /|
| (  \  )| (   ) || (    )||  \  / /  | (  \  )| (   ) || () () || (   ) |   ) (   |  \  ( |
| |   ) || (___) || (____)||  (_/ /   | |   ) || |   | || || || || (___) |   | |   |   \ | |
| |   | ||  ___  ||     __)|   _ (    | |   | || |   | || |(_)| ||  ___  |   | |   | (\ \) |
| |   ) || (   ) || (\ (   |  ( \ \   | |   ) || |   | || |   | || (   ) |   | |   | | \   |
| (__/  )| )   ( || ) \ \__|  /  \ \  | (__/  )| (___) || )   ( || )   ( |___) (___| )  \  |
(______/ |/     \||/   \__/|_/    \/  (______/ (_______)|/     \||/     |\_______/|/    )_)
";
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(titleAscii);
            Console.ResetColor();

            Console.WriteLine($"You are the Dark Lord. You will rule for {s.MaxYears} years. Good luck!\n");

            while (s.Year <= s.MaxYears)
            {
                PrintStatus();
                int landPrice = s.Rnd.Next(15, 26);

                int buy = PromptInt($"Land price: {landPrice} grain per acre. Acres to BUY? (Enter 0 to SELL) ", 0, s.Grain / Math.Max(1, landPrice));
                int sell = 0;
                if (buy == 0) sell = PromptInt("Acres to SELL? ", 0, s.Land);

                if (buy > 0)
                {
                    int cost = buy * landPrice;
                    s.Land += buy;
                    s.Grain -= cost;
                    Console.WriteLine($"Bought {buy} acres for {cost} grain.");
                }
                if (sell > 0)
                {
                    int gain = sell * landPrice;
                    s.Land -= sell;
                    s.Grain += gain;
                    Console.WriteLine($"Sold {sell} acres for {gain} grain.");
                }

                int maxPlantable = Math.Min(s.Land, s.Slaves + s.Population);
                maxPlantable = Math.Min(maxPlantable, s.Grain);
                int plant = PromptInt($"Acres to plant (max {maxPlantable})? ", 0, maxPlantable);
                s.Grain -= plant;

                int feed = PromptInt($"Grain to feed peasants (each person needs 20 grain) — max {s.Grain + plant}? ", 0, s.Grain + plant);
                if (feed > s.Grain) feed = s.Grain;
                s.Grain -= feed;

                int manaToSpend = PromptInt($"Spend mana to boost harvest? (0 - {s.Mana}) ", 0, s.Mana);
                s.Mana -= manaToSpend;

                int peopleFed = feed / 20;
                int starved = Math.Max(0, s.Population - peopleFed);
                if (starved > 0) s.Population -= starved;

                int immigrants = (starved == 0) ? s.Rnd.Next(0, 6) : 0;
                s.Population += immigrants;

                int baseYield = s.Rnd.Next(2, 6);
                double manaMultiplier = 1.0 + (manaToSpend * 0.02);
                int yieldPerAcre = (int)Math.Max(0, Math.Round(baseYield * manaMultiplier));
                int harvest = plant * yieldPerAcre;
                s.Grain += harvest;

                int rats = s.Rnd.Next(0, Math.Max(1, s.Grain / 10 + 1));
                s.Grain = Math.Max(0, s.Grain - rats);

                int soldierUpkeep = s.Soldiers * 2;
                if (s.Grain >= soldierUpkeep) s.Grain -= soldierUpkeep;
                else
                {
                    int shortage = soldierUpkeep - s.Grain;
                    int deserters = Math.Max(1, shortage / 5);
                    deserters = Math.Min(deserters, s.Soldiers);
                    s.Soldiers -= deserters;
                    s.Grain = Math.Max(0, s.Grain - (soldierUpkeep - shortage));
                    Console.WriteLine($"There is not enough grain to feed all of your soldiers: {deserters} soldiers deserted.");
                }

                s.Mana += s.Rnd.Next(1, 4) + s.Soldiers / 10;
                if (s.Rnd.NextDouble() < 0.05)
                {
                    int found = s.Rnd.Next(1, 3);
                    s.Crystals += found;
                    Console.WriteLine($"You discovered {found} crystal(s) while mining.");
                }

                s.Slaves = Math.Max(0, s.Slaves + s.Rnd.Next(-1, 2));
                eventSystem.RunEvents();

                Console.WriteLine("\n=== End of Year Report ===");
                Console.WriteLine($"{starved} people starved.");
                Console.WriteLine($"{immigrants} thralls flocked to your banner.");
                Console.WriteLine($"Harvest: {yieldPerAcre} bushels/acre = {harvest} total.");
                Console.WriteLine($"Pesky rats ate {rats} bushels!");
                Console.WriteLine($"Land price this year: {landPrice} grain/acre.");
                Console.WriteLine("==========================");

                s.Year++;
                if (s.Population <= 0)
                {
                    Console.WriteLine("All of your peons have perished. The Dark Domain has fallen. Game over.");
                    break;
                }
            }

            Console.WriteLine("\n=== Final Report ===");
            Console.WriteLine($"Year reached: {s.Year - 1}");
            Console.WriteLine($"Population: {s.Population}");
            Console.WriteLine($"Slaves: {s.Slaves}");
            Console.WriteLine($"Soldiers: {s.Soldiers}");
            Console.WriteLine($"Land: {s.Land} acres");
            Console.WriteLine($"Grain: {s.Grain} bushels");
            Console.WriteLine($"Mana: {s.Mana}");
            Console.WriteLine($"Crystals: {s.Crystals}");
            Console.WriteLine("\nThank you for playing Dark Domain!");
        }

        private void PrintStatus()
        {
            Console.WriteLine($"\n--- Year {s.Year}/{s.MaxYears} ---");
            Console.WriteLine($"Population: {s.Population}");
            Console.WriteLine($"Slaves:     {s.Slaves}");
            Console.WriteLine($"Soldiers:   {s.Soldiers}");
            Console.WriteLine($"Land:       {s.Land} acres");
            Console.WriteLine($"Grain:      {s.Grain} bushels");
            Console.WriteLine($"Mana:       {s.Mana}");
            Console.WriteLine($"Crystals:   {s.Crystals}");
        }

        private int PromptInt(string prompt, int min, int max)
        {
            while (true)
            {
                Console.Write(prompt);
                string line = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(line)) return 0;
                if (int.TryParse(line.Trim(), out int v))
                {
                    if (v < min || v > max) { Console.WriteLine($"Enter a number between {min} and {max}."); continue; }
                    return v;
                }
                Console.WriteLine("Please enter a valid number.");
            }
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            GameState tempState = new GameState();
            string titleAscii = @"
 ______   _______  _______  _          ______   _______  _______  _______ _________ _       
(  __  \ (  ___  )(  ____ )| \    /\  (  __  \ (  ___  )(       )(  ___  )\__   __/( (    /|
| (  \  )| (   ) || (    )||  \  / /  | (  \  )| (   ) || () () || (   ) |   ) (   |  \  ( |
| |   ) || (___) || (____)||  (_/ /   | |   ) || |   | || || || || (___) |   | |   |   \ | |
| |   | ||  ___  ||     __)|   _ (    | |   | || |   | || |(_)| ||  ___  |   | |   | (\ \) |
| |   ) || (   ) || (\ (   |  ( \ \   | |   ) || |   | || |   | || (   ) |   | |   | | \   |
| (__/  )| )   ( || ) \ \__|  /  \ \  | (__/  )| (___) || )   ( || )   ( |___) (___| )  \  |
(______/ |/     \||/   \__/|_/    \/  (______/ (_______)|/     \||/     |\_______/|/    )_)
";
            string tagline = $"You are the Dark Lord. You will rule for {tempState.MaxYears} years. Good luck!\n";

            while (true)
            {
                Console.Clear();
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine(titleAscii);
                Console.ResetColor();
                Console.WriteLine(tagline);

                Console.WriteLine("1. Start Game");
                Console.WriteLine("2. How to Play");
                Console.WriteLine("3. Exit");
                Console.Write("Choose an option: ");

                string input = Console.ReadLine();
                if (input == "1")
                {
                    Console.Clear();
                    var game = new Game();
                    game.Run();
                    Console.WriteLine("\nPress any key to return to menu...");
                    Console.ReadKey();
                }
                else if (input == "2")
                {
                    Console.Clear();
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine(titleAscii);
                    Console.ResetColor();
                    Console.WriteLine(tagline);
                    ShowRules();
                    Console.WriteLine("\nPress any key to return to menu...");
                    Console.ReadKey();
                }
                else if (input == "3")
                {
                    break;
                }
            }
        }

        static void ShowRules()
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("=== How to Play ===\n");
            Console.ResetColor();

            Console.WriteLine("Objective:");
            Console.WriteLine("  * Rule your Dark Domain and maintain your population, resources, and power.\n");

            Console.WriteLine("Resources:");
            Console.WriteLine("  * Population: Your peasants. They will starve if not fed.");
            Console.WriteLine("  * Slaves: Work your land.");
            Console.WriteLine("  * Soldiers: Protect your realm and counter threats. They will desert you if not fed.");
            Console.WriteLine("  * Land: Buy or sell land each year. Plant crops on it.");
            Console.WriteLine("  * Grain: Used to feed people, plant crops, and maintain soldiers.");
            Console.WriteLine("  * Mana: Magical energy that can be used to boost grain yield.");
            Console.WriteLine("  * Crystals: Rare magical resources. Nice to look at.\n");

            Console.WriteLine("Gameplay");
            Console.WriteLine("  1. Decide whether to buy or sell land.");
            Console.WriteLine("  2. Plant crops using slaves and population.");
            Console.WriteLine("  3. Feed your people (each peasant needs 20 grain).");
            Console.WriteLine("  4. Optionally spend mana to boost harvest.");
            Console.WriteLine("  5. Soldiers consume a portion of grain for their upkeep. In turn, they will keep your realm defended.");
            Console.WriteLine("  6. Random events may occur.");
            Console.WriteLine("  7. Year ends with a report of harvest, starvation, and population changes.\n");

            Console.WriteLine("Tips:");
            Console.WriteLine("  * Raids can be severe. Keep soldiers well-fed to reduce raid losses!");
            Console.WriteLine("  * Balance land buying/selling with grain.");
            Console.WriteLine("  * Use mana wisely.");
            Console.WriteLine("  * Remember, there are random events each year!");
        }
    }

}
