using StadensFall.Core.Dialogue;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.SyntheticCase;
using StadensFall.TestSupport.Dialogue;
using Xunit;

namespace StadensFall.DialogueEvaluation.Tests;

/// <summary>
/// Task 3.6: the corpus-only profiles of CO-01, CO-03 and CO-04 and the witness-content option that builds the permitted context from the ResponsePlan. The option is the provisional
/// one-call adapter with another context source, and it says so. These tests run no model.
/// </summary>
public sealed class ResponsePlanContextTests
{
    private static readonly SyntheticWorldContextSource Worlds = new();
    private static readonly CorpusProfiles Profiles = CorpusProfiles.Load();
    private static readonly PropositionId CentralTopic = new(AuthoredId.Parse("test.hamn:prop/ragnar-vid-bathuset").Value);

    private static CorpusResident Resident(string id)
    {
        Assert.True(Profiles.TryGet(id, out var resident));
        return resident;
    }

    // ---- the corpus-only profiles ----

    [Fact]
    public void The_three_corpus_persons_have_profiles_that_use_the_established_person_and_attribute_concepts()
    {
        Assert.Equal(["corpus:person/bengt-sandell", "corpus:person/ulla-rosen", "test.hamn:person/maj-lis-ohlsson"], Profiles.Residents.Select(r => r.Id).Order(StringComparer.Ordinal));
        var bengt = Resident("corpus:person/bengt-sandell");
        Assert.Equal(PersonProvenance.RuntimeGenerated, bengt.Profile.Provenance);
        Assert.Equal(PersonProvenance.Authored, Resident("test.hamn:person/maj-lis-ohlsson").Profile.Provenance);
        Assert.IsType<Known<StadensFall.Core.Time.CivilDate>.Approximate>(bengt.Attributes.Birth);
        Assert.IsType<Known<int>.Unknown>(bengt.Attributes.HeightCm);
        Assert.IsType<Known<string>.Unknown>(bengt.Attributes.EyeColour);
        Assert.IsType<Known<decimal>.Unknown>(bengt.Attributes.ShoeSize);
    }

    [Fact]
    public void Every_fact_of_a_profile_plans_to_an_assertion_with_its_wording_and_nothing_else_does()
    {
        foreach (var resident in Profiles.Residents)
        {
            foreach (var topic in resident.Topics)
            {
                var meaning = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(resident.Holdings, topic));
                Assert.All(meaning.Content, a => Assert.True(resident.Texts.ContainsKey(a.Proposition)));
            }

            Assert.DoesNotContain(resident.Holdings.Narratives.Entries, e => e.IsLie || e.KnowledgeExemption is not null || e.Condition is not null || e.Permission != DisclosurePermission.Disclose);
        }
    }

    [Theory]
    [InlineData("corpus:person/bengt-sandell")]
    [InlineData("corpus:person/ulla-rosen")]
    [InlineData("test.hamn:person/maj-lis-ohlsson")]
    public void A_profile_person_has_nothing_to_tell_about_the_central_event_and_holds_no_observation_of_it(string id)
    {
        var resident = Resident(id);

        Assert.IsType<ResponseMeaning.HasNothingToTell>(ResponsePlanner.PlanTopic(resident.Holdings, CentralTopic));
        Assert.False(resident.Holdings.Holds(CentralTopic));
        Assert.Empty(resident.Holdings.Observations);
        Assert.False(resident.Holdings.IsInvolved);
    }

    [Fact]
    public void The_public_report_of_Maj_Lis_is_attributed_to_the_report_and_is_not_her_own_observation()
    {
        var resident = Resident("test.hamn:person/maj-lis-ohlsson");
        var topic = new PropositionId(AuthoredId.Parse("corpus:prop/lokaltidning-notis-om-bathuset").Value);

        var meaning = Assert.IsType<ResponseMeaning.Assert>(ResponsePlanner.PlanTopic(resident.Holdings, topic));

        Assert.Equal(AssertionMode.Report, Assert.Single(meaning.Basis).Mode);
        Assert.Equal(InformationSourceKind.PublicReport, Assert.Single(meaning.Basis).Source);
        Assert.Contains("i tidningen", resident.Texts[topic], StringComparison.Ordinal);
    }

    [Fact]
    public void The_profiles_are_corpus_only_and_are_not_in_any_approved_content_package()
    {
        var content = Path.Combine(SyntheticWorld.RepositoryRoot(), "tests", "fixtures", "content");
        // Maj-Lis Ohlsson already exists as a bare authored person of the town package (identity and unknown attributes only). Her profile facts, and the two generated residents, are not in it.
        var corpusIds = Profiles.Residents.SelectMany(r => r.Topics.Select(t => t.Id.Value).Concat(r.Holdings.Narratives.Entries.Select(e => e.Id.Id.Value))).Append("corpus:").ToArray();
        var offenders = Directory.EnumerateFiles(content, "*.json", SearchOption.AllDirectories)
            .Where(f => corpusIds.Any(id => File.ReadAllText(f).Contains(id, StringComparison.Ordinal)));

        Assert.Empty(offenders);
    }

    // ---- the witness-content option ----

    [Fact]
    public void A_generated_resident_gets_his_profile_as_permitted_context_and_nothing_about_the_case()
    {
        var source = new PlannedContextSource(Worlds, Profiles);

        var permitted = source.ForPerson("hamn", "corpus:person/bengt-sandell");

        Assert.Equal("Bengt Sandell", permitted.PersonName);
        Assert.Contains("Jag är bussförare och kör tidiga pass.", permitted.Lines);
        Assert.Contains("Vi har en hund som heter Sixten.", permitted.Lines);
        Assert.DoesNotContain(permitted.Lines, l => l.Contains("Båthuset", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(permitted.Notes, n => n.Contains("not selected per turn", StringComparison.Ordinal));
        Assert.Contains("bussförare", ProvisionalProviderPipeline.BuildSystemText(permitted), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_disclosing_entry_of_the_approved_synthetic_worlds_plans_consistently_and_every_withholding_entry_gives_the_model_nothing()
    {
        var source = new PlannedContextSource(Worlds, Profiles);
        foreach (var name in new[] { "hamn", "skog" })
        {
            var world = Worlds.WorldFor(name);
            foreach (var person in world.Narratives.Select(n => n.Person.Identity.Text).Distinct(StringComparer.Ordinal))
            {
                var permitted = source.ForPerson(name, person);

                Assert.DoesNotContain(permitted.Notes, n => n.Contains("NoContent", StringComparison.Ordinal));
                var withheld = world.Narratives.Count(n => n.Person.Identity.Text == person && !n.Discloses);
                Assert.Equal(withheld, permitted.Notes.Count(n => n.Contains("planned as Avoid", StringComparison.Ordinal)));
            }
        }
    }

    [Fact]
    public void A_person_who_withholds_gets_no_content()
    {
        var source = new PlannedContextSource(Worlds, Profiles);
        var withholding = source.ForPerson("hamn", "test.hamn:person/siv-holm");

        Assert.Empty(withholding.Lines);
        Assert.Contains(withholding.Notes, n => n.Contains("planned as Avoid", StringComparison.Ordinal));
    }

    [Fact]
    public void A_proposition_note_and_a_proposition_identifier_are_never_wording_so_the_unauthored_synthetic_entries_give_the_model_nothing_and_say_so()
    {
        var source = new PlannedContextSource(Worlds, Profiles);
        var unworded = 0;
        foreach (var name in new[] { "hamn", "skog" })
        {
            var world = Worlds.WorldFor(name);
            var notes = world.Resolver.Packages.SelectMany(p => p.Definitions).Where(d => d.Kind == "proposition").Select(d => d.Body.GetString("note")).OfType<string>().ToArray();
            Assert.NotEmpty(notes);
            foreach (var person in world.Narratives.Select(n => n.Person.Identity.Text).Distinct(StringComparer.Ordinal))
            {
                var permitted = source.ForPerson(name, person);

                Assert.DoesNotContain(permitted.Lines, l => notes.Contains(l));
                Assert.DoesNotContain(permitted.Lines, l => l.Contains(":prop/", StringComparison.Ordinal));
                unworded += permitted.Notes.Count(n => n.Contains("no authored surface fragment words it", StringComparison.Ordinal));
            }
        }

        Assert.True(unworded > 0, "At least one approved synthetic entry discloses, and the approved fixtures have no surface fragment.");
    }

    [Fact]
    public async Task The_option_is_labelled_as_the_provisional_adapter_with_the_plan_and_is_never_the_full_pipeline()
    {
        var factory = new PlannedContextPipelineFactory(new PlannedContextSource(Worlds, Profiles), 50);

        var pipeline = factory.Create(LambdaProvider.Always("Svar."));
        await using var run = await pipeline.OpenAsync(new ScenarioSetup("GR-02", "hamn", "corpus:person/bengt-sandell", [], [], 1), CancellationToken.None);
        var outcome = await run.RunTurnAsync(new TurnInput("Vad jobbar du med?", [], null, "corpus:person/bengt-sandell"), CancellationToken.None);

        Assert.Contains("response-plan", factory.Capabilities.Name, StringComparison.Ordinal);
        Assert.Same(PlannedContextPipelineFactory.PlannedCapabilities, pipeline.Capabilities);
        Assert.True(pipeline.Capabilities.IsProvisional);
        Assert.False(pipeline.Capabilities.ValidatesOutput);
        Assert.False(pipeline.Capabilities.ReportsCommits);
        Assert.Contains("Not the full pipeline", pipeline.Capabilities.Description, StringComparison.Ordinal);
        Assert.Equal(DeliveryKind.UnvalidatedRawOutput, outcome.Delivery);
        Assert.False(outcome.IsDeliveredAnswer);
        Assert.NotEqual(ProvisionalProviderPipelineFactory.ProvisionalCapabilities.Name, factory.Capabilities.Name);
    }

    [Fact]
    public async Task The_witness_content_option_rejects_an_unknown_value_before_anything_runs()
    {
        var error = new StringWriter();

        var code = await Cli.RunAsync(["run", "--provider", "canned", "--tier", "smoke", "--witness-content", "everything"], new StringWriter(), error, CancellationToken.None);

        Assert.Equal(2, code);
        Assert.Contains("--witness-content", error.ToString(), StringComparison.Ordinal);
    }
}
