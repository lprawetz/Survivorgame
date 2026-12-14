using System.Collections.Generic;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Fähigkeiten-Pools je Charakter. Der erste Eintrag ist die Startattacke.
    /// Jeder Aufruf liefert neue Instanzen (jeder Spieler hat eigene Stufen).
    /// </summary>
    public static class AbilityCatalog
    {
        /// <summary>Pool mit ausgerüsteter legendärer Waffe: ersetzt die Starterattacke durch ihre Variante.</summary>
        public static List<Ability> CreatePool(string characterId, string weaponId)
        {
            var pool = CreatePool(characterId);
            Ability variant = weaponId switch
            {
                "vaelithra"   when characterId == "Esmeralda" => new Sonnenfunke(),
                "grollmund"   when characterId == "Rusk"      => new Grollschlag(),
                "nerys"       when characterId == "Thalira"   => new Gezeitenstoss(),
                "himmelsriss" when characterId == "Vehyr"     => new Sturmsalve(),
                "letzteernte" when characterId == "Morvaine"  => new Seelenschnitt(),
                _ => null,
            };
            if (variant != null && pool.Count > 0) pool[0] = variant;
            Characters.CharacterDatabase.All.TryGetValue(characterId ?? "", out var data);
            foreach (var a in pool) a.Character = data;   // Skalierung schon vor dem Erlernen bekannt
            return pool;
        }

        public static List<Ability> CreatePool(string characterId) => characterId switch
        {
            "Esmeralda" => new() { new Feuerball(), new Funkenregen(), new Kronenflammen(), new Phoenixfeder(), new Flammenatem(), new Glutsaat(), new ErbeDerAsche() },
            "Rusk"      => new() { new Steinwurf(), new Erdstampfer(), new Steinwall(), new RollenderFels(), new Dornenpanzer(), new RufDerTiefe(), new Erzader(), new Herausforderung() },
            "Thalira"   => new() { new Wasserkugel(), new Gezeitenwelle(), new Heilquelle(), new Strudel(), new Spiegelbild(), new Regenschleier(), new TraenenDerErinnerung() },
            "Vehyr"     => new() { new Windpfeil(), new Klingenwind(), new Windschleppe(), new Zyklon(), new Scherenschnitt(), new Boeenschild(), new Falkenauge() },
            "Morvaine"   => new() { new Seelenfunke(), new Seelenernte(), new Grabeskaelte(), new Knochenspeer(), new Totenglocke(), new Blutpakt(), new NamenloseSteine() },
            _           => new() { new Feuerball() },
        };
    }
}
