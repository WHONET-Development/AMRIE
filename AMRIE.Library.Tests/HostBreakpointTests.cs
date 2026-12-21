using AMRIE.Library;

namespace AMRIE.Library.Tests;

/// <summary>
/// A prioritized breakpoint type may name one host ("Animal: Dogs"), and the caller can ask which breakpoint was selected.
/// The cases use the CLSI 2026 rows for E. coli.
/// </summary>
public class HostBreakpointTests
{
    private const int Year = 2026;
    private const string Animal = Breakpoint.BreakpointTypes.Animal;
    private const string Human = Breakpoint.BreakpointTypes.Human;

    private static string Dogs => Breakpoint.BreakpointTypes.ForHost(Animal, "Dogs");

    [Fact]
    public void EntryIsBuiltAndParsedWithItsHost()
    {
        Assert.Equal("Animal: Dogs", Dogs);

        Breakpoint.BreakpointTypes.Parse(Dogs, out string type, out string host);
        Assert.Equal(Animal, type);
        Assert.Equal("Dogs", host);

        Breakpoint.BreakpointTypes.Parse("Animal:Horses (adults) ", out type, out host);
        Assert.Equal(Animal, type);
        Assert.Equal("Horses (adults)", host);

        Breakpoint.BreakpointTypes.Parse(Human, out type, out host);
        Assert.Equal(Human, type);
        Assert.Null(host);
    }

    [Fact]
    public void HostsOfATypeAreListed()
    {
        List<string> hosts = Breakpoint.GetHosts(Animal, Year);

        Assert.Contains("Cats", hosts);
        Assert.Contains("Cattle", hosts);
        Assert.Contains("Dogs", hosts);
        Assert.Equal(hosts.OrderBy(host => host, StringComparer.OrdinalIgnoreCase), hosts);
        Assert.Equal(["Human"], Breakpoint.GetHosts(Human));
    }

    [Fact]
    public void TypeWithoutHostStillTakesTheFirstHostInAlphabeticalOrder()
    {
        // Enrofloxacin has E. coli breakpoints for cats, dogs, horses and poultry.
        Breakpoint? selected = Select("eco", "ENR_NM", [Animal]);

        Assert.NotNull(selected);
        Assert.Equal("Cats", selected.HOST);
    }

    [Theory]
    [InlineData("Dogs")]
    [InlineData("Horses")]
    [InlineData("Poultry")]
    [InlineData("dogs")]
    public void TypeWithHostSelectsThatHostOnly(string host)
    {
        Breakpoint? selected = Select("eco", "ENR_NM", [Breakpoint.BreakpointTypes.ForHost(Animal, host)]);

        Assert.NotNull(selected);
        Assert.Equal(Animal, selected.BREAKPOINT_TYPE);
        Assert.Equal(host, selected.HOST, ignoreCase: true);
    }

    [Fact]
    public void HostsAndTypesAreTakenInTheOrderGiven()
    {
        Assert.Equal("Dogs", Select("eco", "AMP_NM", [Dogs, Human])!.HOST);
        Assert.Equal(Human, Select("eco", "AMP_NM", [Human, Dogs])!.BREAKPOINT_TYPE);
        Assert.Equal("Horses", Select("eco", "ENR_NM", [Breakpoint.BreakpointTypes.ForHost(Animal, "Horses"), Dogs])!.HOST);
    }

    [Fact]
    public void HostWithoutABreakpointFallsThroughToTheNextEntry()
    {
        // Ampicillin has no E. coli breakpoint for swine. Ceftiofur has one for cattle only.
        string swine = Breakpoint.BreakpointTypes.ForHost(Animal, "Swine");

        Assert.Equal(Human, Select("eco", "AMP_NM", [swine, Human])!.BREAKPOINT_TYPE);
        Assert.Null(Select("eco", "ENR_NM", [swine]));
        Assert.Null(Select("eco", "TIO_NM", [Dogs]));
        Assert.Equal("Cattle", Select("eco", "TIO_NM", [Dogs, Animal])!.HOST);
    }

    [Fact]
    public void AHostNeverBringsInAnotherHostOrType()
    {
        foreach (string host in Breakpoint.GetHosts(Animal, Year))
        {
            List<Breakpoint> all = Breakpoint.GetApplicableBreakpoints(
                "eco", [], prioritizedGuidelineYears: [Year], prioritizedBreakpointTypes: [Breakpoint.BreakpointTypes.ForHost(Animal, host)]);

            Assert.All(all, breakpoint =>
            {
                Assert.Equal(Animal, breakpoint.BREAKPOINT_TYPE);
                Assert.Equal(host, breakpoint.HOST);
            });
        }
    }

    [Fact]
    public void InterpretationUsesTheHostAndReportsTheBreakpointAcrossCacheHits()
    {
        AntibioticSpecificInterpretationRules.ClearBreakpoints();

        // The same measurement is susceptible by the cat breakpoint and intermediate by the horse breakpoint.
        for (int pass = 0; pass < 2; pass++)
        {
            IsolateInterpretation cat = Interpret([Breakpoint.BreakpointTypes.ForHost(Animal, "Cats"), Human]);
            Assert.Equal(Constants.InterpretationCodes.Susceptible, cat.GetAllInterpretations()["ENR_NM"]);
            Assert.Equal("Cats", cat.GetBreakpoint("ENR_NM")!.HOST);

            IsolateInterpretation horse = Interpret([Breakpoint.BreakpointTypes.ForHost(Animal, "Horses"), Human]);
            Assert.Equal(Constants.InterpretationCodes.Intermediate, horse.GetAllInterpretations()["ENR_NM"]);
            Assert.Equal("Horses", horse.GetBreakpoint("ENR_NM")!.HOST);

            // No human breakpoint for enrofloxacin: nothing is selected and nothing is interpreted.
            IsolateInterpretation human = Interpret([Human]);
            Assert.Equal(Constants.InterpretationCodes.Uninterpretable, human.GetAllInterpretations()["ENR_NM"]);
            Assert.Null(human.GetBreakpoint("ENR_NM"));
            Assert.Equal(Human, human.GetBreakpoint("AMP_NM")!.BREAKPOINT_TYPE);
        }
    }

    [Fact]
    public void AllSelectedBreakpointsAreReturnedByField()
    {
        IsolateInterpretation isolate = Interpret([Dogs, Human]);
        Dictionary<string, Breakpoint> breakpoints = isolate.GetAllBreakpoints();

        Assert.Equal(["AMP_NM", "ENR_NM"], breakpoints.Keys.OrderBy(field => field, StringComparer.Ordinal));
        Assert.All(breakpoints.Values, breakpoint => Assert.Equal("Dogs", breakpoint.HOST));
        Assert.Null(isolate.GetBreakpoint("XXX_NM"));
        Assert.Null(isolate.GetBreakpoint(Constants.KeyFields.ORGANISM));
    }

    private static Breakpoint? Select(string organism, string test, List<string> types) =>
        Breakpoint.GetApplicableBreakpoints(
            organism, [],
            prioritizedGuidelines: [Antibiotic.GuidelineNames.CLSI],
            prioritizedGuidelineYears: [Year],
            prioritizedBreakpointTypes: types,
            prioritizedSitesOfInfection: [.. Constants.SitesOfInfection.DefaultOrder],
            prioritizedWhonetAbxFullDrugCodes: [test],
            returnFirstBreakpointOnly: true).FirstOrDefault();

    private static IsolateInterpretation Interpret(List<string> types)
    {
        Dictionary<string, string> row = new()
        {
            [Constants.KeyFields.ORGANISM] = "eco",
            ["AMP_NM"] = "4",
            ["ENR_NM"] = "0.25"
        };

        return new IsolateInterpretation(row, [.. row.Keys], [], [], guidelineYear: Year,
            prioritizedBreakpointTypes: types, prioritizedSitesOfInfection: [.. Constants.SitesOfInfection.DefaultOrder]);
    }
}
