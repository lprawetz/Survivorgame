using System.Collections.Generic;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Fähigkeiten-Pools je Charakter. Der erste Eintrag ist die Startattacke.
    /// Jeder Aufruf liefert neue Instanzen (jeder Spieler hat eigene Stufen).
    /// </summary>
    public static class AbilityCatalog
    {
        public static List<Ability> CreatePool(string characterId) => characterId switch
        {
            "Esmeralda" => new() { new Feuerball(), new Funkenregen(), new Kronenflammen(), new Phoenixfeder(), new Flammenatem(), new Glutsaat(), new ErbeDerAsche() },
            "Rusk"      => new() { new Steinwurf(), new Erdstampfer(), new Steinwall(), new RollenderFels(), new Dornenpanzer(), new RufDerTiefe(), new Erzader() },
            "Thalira"   => new() { new Wasserkugel(), new Gezeitenwelle(), new Heilquelle(), new Strudel(), new Spiegelbild(), new Regenschleier(), new TraenenDerErinnerung() },
            "Vehyr"     => new() { new Windpfeil(), new Klingenwind(), new Windschleppe(), new Zyklon(), new Scherenschnitt(), new Boeenschild(), new Falkenauge() },
            "Morvaine"   => new() { new Seelenfunke(), new Seelenernte(), new Grabeskaelte(), new Knochenspeer(), new Totenglocke(), new Blutpakt(), new NamenloseSteine() },
            _           => new() { new Feuerball() },
        };
    }
}
