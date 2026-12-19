using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities;

namespace DotNet8.WebApi.Services
{
    /// <summary>
    /// Beispieldaten für das Demo-Konto: drei Grünflächen, gut ein Dutzend Bäume und Kontrollen mit
    /// typischen Befunden. Die Daten liegen relativ zum Zeitpunkt des Zurücksetzens, damit es immer
    /// fällige, überfällige und frisch kontrollierte Bäume gibt.
    /// </summary>
    public static class DemoSeedData
    {
        private const string Vital1 = "1 - Ohne Schadensmerkmale";
        private const string Vital2 = "2 - Schwach geschädigt, kränkelnd";
        private const string Vital3 = "3 - Mittelstark geschädigt, krank";
        private const string Youth = "Jugendphase";
        private const string Mature = "Reifungsphase";
        private const string Aging = "Alterungsphase";

        private sealed record AreaSpec(string Name, double Lat, double Lng, string? Contact, string? Email, TreeSpec[] Trees);

        private sealed record TreeSpec(
            string Species, double DLat, double DLng, double Height, double Crown, int Trunks, double Diameter,
            string Traffic, params InspectionSpec[] Inspections);

        private sealed record InspectionSpec(
            int MonthsAgo, int Interval, bool Safe, string Vitality, string Stage, string Description,
            string Deadline = "", string[]? Measures = null,
            Action<CrownInspection>? Crown = null, Action<TrunkInspection>? Trunk = null, Action<StemBaseInspection>? StemBase = null);

        private static readonly (string Name, string Description)[] MeasureCatalog =
        {
            ("Totholzentfernung", "Totholz ab 3 cm Ø über Wegen, Spiel- und Aufenthaltsflächen entfernen"),
            ("Lichtraumprofil herstellen", "Über Gehwegen 2,50 m, über Fahrbahnen 4,50 m freischneiden"),
            ("Kronenpflege", "Reibeäste, Konkurrenztriebe und Schwachäste fachgerecht entfernen"),
            ("Kronensicherung", "Dynamische Kronensicherung einbauen bzw. Zustand prüfen"),
            ("Eingehende Untersuchung", "Stammfuß mit Schalltomograph untersuchen lassen"),
            ("Fällung", "Baum fällen, Stubben fräsen, Ersatzpflanzung vorsehen"),
        };

        private static readonly AreaSpec[] Areas =
        {
            new("Kurpark Lindenhof", 48.1642, 11.6056, "Stadt Musterstadt, Gartenamt – Frau Berger", "gartenamt@example.com", new[]
            {
                new TreeSpec("Winter-Linde (Tilia cordata)", 0.00022, 0.00031, 18, 12, 1, 54, "Höher",
                    new InspectionSpec(25, 12, true, Vital1, Mature, "Baum vital, keine Maßnahmen."),
                    new InspectionSpec(13, 12, false, Vital2, Mature,
                        "Totholz über dem Spielplatzweg. Nach der Entfernung ist der Baum wieder verkehrssicher.",
                        "Innerhalb von 4 Wochen", new[] { "Totholzentfernung" },
                        Crown: c => { c.Deadwood = true; c.DeadwoodDescription = "Totholz Ø ca. 6 cm über dem Spielplatzweg"; c.Notes = "Krone gut entwickelt, im Südteil einzelne trockene Äste."; },
                        Trunk: t => { t.WoundCallusRidge = true; t.WoundCallusRidgeDescription = "Alte Schnittwunde in 2 m Höhe, Kallus gut ausgebildet"; })),
                new TreeSpec("Stiel-Eiche (Quercus robur)", 0.00051, -0.00012, 24, 18, 1, 92, "Höher",
                    new InspectionSpec(2, 12, true, Vital1, Aging, "Altbaum in gutem Zustand. Spechtloch ohne Fäule, weiter beobachten.",
                        Crown: c => { c.WoodpeckerHole = true; c.WoodpeckerHoleDescription = "Spechtloch in ca. 9 m Höhe, Starkast Richtung Osten"; c.HabitatStructure = true; c.HabitatStructureDescription = "Habitatbaum, Fledermausquartier möglich"; })),
                new TreeSpec("Spitz-Ahorn (Acer platanoides)", -0.00018, 0.00044, 14, 9, 1, 38, "Keine",
                    new InspectionSpec(11, 12, true, Vital1, Mature, "Lichtraumprofil über dem Hauptweg herstellen.",
                        "Bis zur nächsten Kontrolle", new[] { "Lichtraumprofil herstellen" },
                        Crown: c => { c.ClearanceProfile2_50m = true; c.ClearanceProfile2_50mDescription = "Äste hängen über dem Hauptweg auf ca. 2,10 m"; })),
                new TreeSpec("Rotbuche (Fagus sylvatica)", 0.00034, 0.00062, 26, 20, 1, 105, "Höher",
                    new InspectionSpec(14, 12, true, Vital3, Aging,
                        "Fruchtkörper am Stammfuß, Verdacht auf Brandkrustenpilz. Eingehende Untersuchung beauftragen.",
                        "Innerhalb von 3 Monaten", new[] { "Eingehende Untersuchung" },
                        Crown: c => { c.TopDieback = true; c.TopDiebackDescription = "Leichte Wipfeldürre im Kronenmantel"; },
                        StemBase: s => { s.FungalFruitingBody = true; s.FungalFruitingBodyDescription = "Krustenartiger Fruchtkörper an der Wurzelanlauf Nordseite"; s.Cavity = true; s.CavityDescription = "Kleine Höhlung zwischen zwei Wurzelanläufen"; })),
                new TreeSpec("Gemeine Esche (Fraxinus excelsior)", -0.00041, -0.00027, 20, 13, 1, 61, "Höher"),
            }),
            new("Grundschule am Rosenhang – Pausenhof", 48.1580, 11.5920, "Hausmeister Herr Kaya", "hausmeister@example.com", new[]
            {
                new TreeSpec("Platane (Platanus × hispanica)", 0.00012, 0.00018, 22, 16, 1, 78, "Höher",
                    new InspectionSpec(6, 6, true, Vital1, Mature, "Kronensicherung geprüft, Seile in Ordnung.",
                        Crown: c => { c.CrownSecured = true; c.CrownSecuredDescription = "Dynamische Kronensicherung (2 Seile) aus 2019, Zustand gut"; c.TensionFork = true; c.TensionForkDescription = "Zwiesel in 4 m Höhe"; })),
                new TreeSpec("Hainbuche (Carpinus betulus)", -0.00009, 0.00025, 9, 6, 3, 24, "Keine",
                    new InspectionSpec(3, 12, true, Vital1, Youth, "Junger Baum, mehrstämmig, ohne Befund.")),
                new TreeSpec("Robinie (Robinia pseudoacacia)", 0.00021, -0.00016, 16, 11, 1, 47, "Höher",
                    new InspectionSpec(1, 6, false, Vital3, Aging,
                        "Starkast mit Längsriss über dem Fahrradständer. Ast sofort entfernen, Bereich bis dahin absperren.",
                        "Sofort", new[] { "Kronenpflege", "Totholzentfernung" },
                        Crown: c => { c.LongitudinalCrack = true; c.LongitudinalCrackDescription = "Längsriss am Starkast Richtung Fahrradständer, ca. 80 cm lang"; c.Deadwood = true; c.DeadwoodDescription = "Mehrere Totäste bis 8 cm Ø"; },
                        Trunk: t => { t.Leaning = true; t.LeaningDescription = "Leichte Neigung Richtung Schulhof, Wurzelteller ohne Auffälligkeiten"; })),
                new TreeSpec("Feld-Ahorn (Acer campestre)", -0.00017, -0.00021, 11, 8, 1, 31, "Keine",
                    new InspectionSpec(12, 12, true, Vital2, Mature, "Rindenschaden durch Mäharbeiten, Stammschutz empfohlen.",
                        StemBase: s => { s.CompressionDamage = true; s.CompressionDamageDescription = "Anfahrschaden durch Aufsitzmäher"; },
                        Trunk: t => { t.MowingDamage = true; t.MowingDamageDescription = "Rinde auf 15 cm Breite verletzt"; })),
            }),
            new("Wohnanlage Eichenweg 12–18", 48.1701, 11.6152, "Hausverwaltung Sommer GmbH", "info@example.com", new[]
            {
                new TreeSpec("Hänge-Birke (Betula pendula)", 0.00008, 0.00014, 17, 8, 1, 36, "Höher",
                    new InspectionSpec(19, 12, false, Vital3, Aging,
                        "Baum stark geschädigt, Fällung empfohlen. Ersatzpflanzung mit der Hausverwaltung abstimmen.",
                        "Innerhalb von 3 Monaten", new[] { "Fällung" },
                        Crown: c => { c.TopDieback = true; c.TopDiebackDescription = "Ausgeprägte Wipfeldürre, ca. 40 % der Krone abgestorben"; c.Deadwood = true; c.DeadwoodDescription = "Starkes Totholz über dem Zugang Haus 14"; },
                        Trunk: t => { t.FungalFruitingBody = true; t.FungalFruitingBodyDescription = "Birkenporling in ca. 5 m Höhe"; })),
                new TreeSpec("Vogel-Kirsche (Prunus avium)", -0.00011, 0.00009, 10, 7, 2, 28, "Keine",
                    new InspectionSpec(5, 12, true, Vital2, Mature, "Harzfluss an der Stammbasis, weiter beobachten.",
                        Trunk: t => { t.ResinFlow = true; t.ResinFlowDescription = "Gummifluss am Stamm in 1 m Höhe"; })),
                new TreeSpec("Säulen-Hainbuche (Carpinus betulus 'Fastigiata')", 0.00015, -0.00019, 8, 4, 1, 19, "Keine"),
                new TreeSpec("Walnuss (Juglans regia)", -0.00022, -0.00008, 15, 14, 1, 52, "Niedriger",
                    new InspectionSpec(8, 12, true, Vital1, Mature, "Kronenpflege: Reibeäste über dem Spielplatz entfernen.",
                        "Bis zur nächsten Kontrolle", new[] { "Kronenpflege" },
                        Crown: c => { c.RubbingBranches = true; c.RubbingBranchesDescription = "Zwei Äste reiben im unteren Kronenbereich"; })),
            }),
        };

        public static async Task SeedAsync(AppDbContext db, int userId, DateTime nowUtc, CancellationToken ct)
        {
            var measures = MeasureCatalog
                .Select(m => new ArboriculturalMeasure { UserId = userId, MeasureName = m.Name, Description = m.Description })
                .ToList();
            db.ArboriculturalMeasures.AddRange(measures);

            var number = 1;
            var plan = new List<(Tree Tree, TreeSpec Spec)>();
            foreach (var area in Areas)
            {
                var greenArea = new GreenArea
                {
                    UserId = userId,
                    Name = area.Name,
                    Latitude = area.Lat,
                    Longitude = area.Lng,
                    ContactName = area.Contact,
                    ContactEmail = area.Email
                };
                db.GreenAreas.Add(greenArea);
                await db.SaveChangesAsync(ct);

                foreach (var spec in area.Trees)
                {
                    var tree = new Tree
                    {
                        UserId = userId,
                        GreenAreaId = greenArea.Id,
                        Number = number++,
                        Species = spec.Species,
                        Latitude = Math.Round(area.Lat + spec.DLat, 6),
                        Longitude = Math.Round(area.Lng + spec.DLng, 6),
                        TreeSizeMeters = spec.Height,
                        CrownDiameterMeters = spec.Crown,
                        NumberOfTrunks = spec.Trunks,
                        TrunkDiameter1 = spec.Diameter,
                        TrunkDiameter2 = spec.Trunks >= 2 ? Math.Round(spec.Diameter * 0.8) : 0,
                        TrunkDiameter3 = spec.Trunks >= 3 ? Math.Round(spec.Diameter * 0.6) : 0,
                        TrafficSafetyExpectation = spec.Traffic,
                        // Nie kontrolliert: wie in der App.
                        NextInspection = DateTime.MinValue
                    };
                    db.Trees.Add(tree);
                    plan.Add((tree, spec));
                }
            }
            await db.SaveChangesAsync(ct);

            foreach (var (tree, spec) in plan)
            {
                Inspection? latest = null;
                foreach (var item in spec.Inspections.OrderByDescending(i => i.MonthsAgo))
                {
                    var crown = new CrownInspection();
                    var trunk = new TrunkInspection();
                    var stemBase = new StemBaseInspection();
                    item.Crown?.Invoke(crown);
                    item.Trunk?.Invoke(trunk);
                    item.StemBase?.Invoke(stemBase);

                    var inspection = new Inspection
                    {
                        UserId = userId,
                        TreeId = tree.Id,
                        // Vormittags, damit die Uhrzeit in den Protokollen realistisch aussieht.
                        PerformedAt = nowUtc.Date.AddMonths(-item.MonthsAgo).AddDays(-(tree.Number % 9)).AddHours(8 + tree.Number % 4),
                        IsSafeForTraffic = item.Safe,
                        Vitality = item.Vitality,
                        DevelopmentalStage = item.Stage,
                        Description = item.Description,
                        MeasureDeadline = item.Deadline,
                        NewInspectionIntervall = item.Interval,
                        CrownInspection = crown,
                        TrunkInspection = trunk,
                        StemBaseInspection = stemBase,
                        ArboriculturalMeasures = (item.Measures ?? Array.Empty<string>())
                            .Select(name => measures.First(m => m.MeasureName == name))
                            .ToList()
                    };
                    db.Inspections.Add(inspection);
                    latest = inspection;
                }
                if (latest != null)
                {
                    await db.SaveChangesAsync(ct);
                    tree.LastInspectionId = latest.Id;
                    tree.NextInspection = latest.PerformedAt.AddMonths(latest.NewInspectionIntervall);
                }
            }
            await db.SaveChangesAsync(ct);
        }
    }
}
