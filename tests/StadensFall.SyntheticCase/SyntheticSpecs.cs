using StadensFall.Core.Investigation;

namespace StadensFall.SyntheticCase;

/// <summary>
/// The two independent synthetic content definitions (task 2.31). They share no package, no identifier namespace, no person, no place, no rule and no word of authored text:
/// <c>test.hamn</c> (a death at a boathouse) and <c>test.skog</c> (a missing treasurer). The same engine code runs both, and the evaluation differs only because the content differs.
/// All player-facing text is Swedish. Both are internal and synthetic, and neither is the official first Mystery.
/// </summary>
public static class SyntheticSpecs
{
    private const AcquisitionMethods DocumentMethods = AcquisitionMethods.Photograph | AcquisitionMethods.Copy;
    private const AcquisitionMethods ItemMethods = AcquisitionMethods.Photograph | AcquisitionMethods.Secure;

    /// <summary>The two definitions, in a fixed order.</summary>
    public static IReadOnlyList<SyntheticSpec> All => [Hamn, Skog];

    /// <summary>A death at a boathouse. Correct suspect: Ragnar Ek. A misleading informant (Tore Nyman, a mistaken belief), a liar (Ragnar Ek) and a person who withholds (Siv Holm).</summary>
    public static SyntheticSpec Hamn { get; } = new(
        "hamn",
        "synthetic-hamn",
        "test.hamn:pkg/campaign",
        "test.hamn:pkg/case",
        "test.hamn:pkg/town",
        "test.hamn:mystery/bathuset",
        [
            new("test.hamn:location/bathuset", "Båthuset"),
            new("test.hamn:location/hamnkontoret", "Hamnkontoret"),
            new("test.hamn:location/polisstationen", "Polisstationen"),
            new("test.hamn:location/torget", "Torget"),
        ],
        "test.hamn:location/polisstationen",
        [
            new("ragnar", "test.hamn:person/ragnar-ek"),
            new("siv", "test.hamn:person/siv-holm"),
            new("gunnel", "test.hamn:person/gunnel-strand"),
            new("tore", "test.hamn:person/tore-nyman"),
            new("viktor", "test.hamn:person/viktor-lind"),
            new("maj-lis", "test.hamn:person/maj-lis-ohlsson"),
            new("olle", "test.hamn:person/olle-dahl"),
        ],
        [
            new(
                "besoksbok",
                "test.hamn:record/besoksbok",
                "Besöksboken",
                SourceKind.Document,
                "test.hamn:location/hamnkontoret",
                DocumentMethods,
                "Besöksbok, Hamnkontoret. Sida 1: 7 mars, 19.55. Ragnar Ek skriver in sig för att hämta utrustning i Båthuset. Sida 2: 7 mars, 21.10. Hamnvakten noterar att Eks båt ligger vid Båthusets brygga.",
                "Låg framme på disken i Hamnkontoret.",
                [
                    new("sida-1", "test.hamn:area/sida-1", "Sida 1: 7 mars, 19.55. Ragnar Ek skriver in sig för att hämta utrustning i Båthuset."),
                    new("sida-2", "test.hamn:area/sida-2", "Sida 2: 7 mars, 21.10. Hamnvakten noterar att Eks båt ligger vid Båthusets brygga."),
                ]),
            new(
                "nyckel",
                "test.hamn:object/nyckel",
                "Nyckeln",
                SourceKind.PhysicalItem,
                "test.hamn:location/bathuset",
                ItemMethods,
                "En mässingsnyckel märkt 'Båthus 2'. Den låg under en trasmatta vid dörren. Initialerna R.E. är ingraverade i nyckelhuvudet."),
            new(
                "forhor-gunnel",
                "test.hamn:record/forhor-gunnel",
                "Förhörsutskrift, Gunnel Strand",
                SourceKind.Document,
                "test.hamn:location/polisstationen",
                DocumentMethods,
                "Utskrift av förhör med Gunnel Strand, 8 mars. 'Jag gick förbi Båthuset vid åttatiden och såg Ragnar Eks båt ligga vid bryggan. Det lyste i fönstret.'"),
            new(
                "forhor-tore",
                "test.hamn:record/forhor-tore",
                "Förhörsutskrift, Tore Nyman",
                SourceKind.Document,
                "test.hamn:location/polisstationen",
                DocumentMethods,
                "Utskrift av förhör med Tore Nyman, 8 mars. 'Jag tycker mig ha sett Siv Holm utanför Båthuset, men det var mörkt och jag såg henne bara på avstånd.'"),
            new(
                "hotellkvitto",
                "test.hamn:record/hotellkvitto",
                "Hotellkvittot",
                SourceKind.Document,
                "test.hamn:location/polisstationen",
                DocumentMethods,
                "Kvitto från Hotell Strandvik, 7 mars, utställt på R. Ek. Klockslaget 20.05 är påskrivet för hand. Betalning med kort. På baksidan står med blyerts: 'Skulden till Lind måste betalas före fredag, annars förlorar jag båten.'"),
            new(
                "skuldbrev",
                "test.hamn:record/skuldbrev",
                "Skuldebrevet",
                SourceKind.Document,
                "test.hamn:location/bathuset",
                DocumentMethods,
                "Skuldebrev. Ragnar Ek erkänner skuld på 180 000 kronor till Viktor Lind. Förfallodag 1 mars. Anteckning på baksidan: 'Ej betald.'",
                "Låg i en skrivbordslåda i Båthuset."),
            new(
                "anslagstavla",
                "test.hamn:record/anslagstavla",
                "Anslagstavlan",
                SourceKind.Document,
                "test.hamn:location/torget",
                DocumentMethods,
                "Anslagstavlan vid torget: Loppis vid kyrkan på lördag. Fiskebodarna stänger klockan 18 under mars."),
            new(
                "fiskenat",
                "test.hamn:object/fiskenat",
                "Fisknätet",
                SourceKind.PhysicalItem,
                "test.hamn:location/hamnkontoret",
                ItemMethods,
                "Ett hopvikt fisknät med blå flöten."),
        ],
        [
            new("gunnel", "Vad såg du vid Båthuset?", "test.hamn:prop/ragnar-vid-bathuset", "Jag såg Ragnar Eks båt ligga vid Båthusets brygga vid åttatiden."),
            new("tore", "Vem såg du vid Båthuset?", "test.hamn:prop/siv-vid-bathuset", "Jag tycker mig ha sett Siv Holm där, men det var mörkt."),
            new("ragnar", "Var var du kvällen den 7 mars?", "test.hamn:prop/ragnar-var-hemma", "Jag var hemma hela kvällen."),
            new("siv", "Var du vid Båthuset?", "test.hamn:prop/siv-vid-bathuset", "Det vill jag inte prata om."),
        ],
        [
            new(
                "sammanfattning",
                "test.hamn:archive/sammanfattning-forhor-gunnel",
                "Sammanfattning av förhör med Gunnel Strand",
                "Sammanfattning upprättad av utredningssekreterare. Vittnet uppger att hon vid åttatiden såg Ragnar Eks båt ligga vid Båthusets brygga. Det lyste i fönstret.",
                "Ur förundersökningsregistret.",
                0),
            new("brand", "test.hamn:archive/brand-hamnen-1998", "Brand vid fiskebodarna 1998", "Branden orsakades av en kvarglömd värmefläkt. Inga personskador. Ärendet lades ned.", "Ur polisens arkiv.", 0),
            new(
                "intern",
                "test.hamn:archive/internutredning-2004",
                "Intern utredning 2004",
                "Utredningen gäller en intern personalfråga och är begränsad till åklagare.",
                null,
                0,
                "test.hamn:access/aklagare"),
            new("senare", "test.hamn:archive/forsvinnande-strandvagen", "Försvinnande vid Strandvägen", "Ärendet avslutades utan åtgärd.", null, 400),
        ],
        "Ragnar Ek gick in i Båthuset med sin nyckel för att göra upp om skulden till Viktor Lind. Hotellkvittots klockslag är påskrivet för hand och visar inte var han var när det hände. Tore Nymans uppgift om Siv Holm bygger på ett misstag i mörkret.");

    /// <summary>A missing treasurer. Correct suspect: Bo Wikner. A misleading informant who lies (Arne Falk), an honest witness (Britt Öst), hearsay (Karin Lund) and a person who withholds (Lena Sjö).</summary>
    public static SyntheticSpec Skog { get; } = new(
        "skog",
        "synthetic-skog",
        "test.skog:pkg/campaign",
        "test.skog:pkg/case",
        "test.skog:pkg/town",
        "test.skog:mystery/kassoren",
        [
            new("test.skog:location/klubbhuset", "Klubbhuset"),
            new("test.skog:location/polisstationen", "Polisstationen"),
            new("test.skog:location/skogsvagen", "Skogsvägen"),
            new("test.skog:location/stugan", "Klubbstugan"),
        ],
        "test.skog:location/polisstationen",
        [
            new("bo", "test.skog:person/bo-wikner"),
            new("lena", "test.skog:person/lena-sjo"),
            new("arne", "test.skog:person/arne-falk"),
            new("britt", "test.skog:person/britt-ost"),
            new("elin", "test.skog:person/elin-backe"),
            new("karin", "test.skog:person/karin-lund"),
            new("stig", "test.skog:person/stig-aberg"),
        ],
        [
            new(
                "kassabok",
                "test.skog:record/kassabok",
                "Kassaboken",
                SourceKind.Document,
                "test.skog:location/klubbhuset",
                DocumentMethods,
                "Kassabok, Skogsbyns IF. Kvartal 1: Utbetalningar om 240 000 kronor har bokförts på ett konto som kontrollerats av ordföranden Bo Wikner. Kvartal 2: Elin Backe har skrivit i marginalen: 'Verifikat saknas.'",
                "Låg i ett olåst skåp i Klubbhuset.",
                [
                    new("kvartal-1", "test.skog:area/kvartal-1", "Kvartal 1: Utbetalningar om 240 000 kronor har bokförts på ett konto som kontrollerats av ordföranden Bo Wikner."),
                    new("kvartal-2", "test.skog:area/kvartal-2", "Kvartal 2: Elin Backe har skrivit i marginalen: 'Verifikat saknas.'"),
                ]),
            new(
                "stugnyckel",
                "test.skog:object/stugnyckel",
                "Stugnyckeln",
                SourceKind.PhysicalItem,
                "test.skog:location/stugan",
                ItemMethods,
                "En stugnyckel med blå bricka märkt 'Klubbstugan'. Den låg i handskfacket på en lastbil som är registrerad på Bo Wikner."),
            new(
                "vagbomslogg",
                "test.skog:record/vagbomslogg",
                "Vägbommens logg",
                SourceKind.Document,
                "test.skog:location/skogsvagen",
                DocumentMethods,
                "Utdrag ur vägbommens logg, Skogsvägen. 12 september, 21.42: passage in, registreringsnummer ABC 123. 12 september, 23.15: passage ut, samma nummer. Fordonet är registrerat på Bo Wikner."),
            new(
                "forhor-britt",
                "test.skog:record/forhor-britt",
                "Förhörsutskrift, Britt Öst",
                SourceKind.Document,
                "test.skog:location/polisstationen",
                DocumentMethods,
                "Utskrift av förhör med Britt Öst, 13 september. 'Jag såg en lastbil stå vid stugan vid tiotiden. Jag tror att det var Bo Wikners.'"),
            new(
                "forhor-arne",
                "test.skog:record/forhor-arne",
                "Förhörsutskrift, Arne Falk",
                SourceKind.Document,
                "test.skog:location/polisstationen",
                DocumentMethods,
                "Utskrift av förhör med Arne Falk, 13 september. 'Lenas bil stod vid stugan. Jag är helt säker.'"),
            new(
                "motesprotokoll",
                "test.skog:record/motesprotokoll",
                "Mötesprotokollet",
                SourceKind.Document,
                "test.skog:location/klubbhuset",
                DocumentMethods,
                "Protokoll från styrelsemötet i Klubbhuset, 12 september. Bo Wikner antecknas som närvarande vid mötets början klockan 19.00. Avgångstid är inte noterad. Under punkt 4 antecknas att Elin Backe begärde verifikat för utbetalningarna och att Bo Wikner svarade att de inte kunde visas upp."),
            new(
                "anslag",
                "test.skog:record/anslag",
                "Anslaget",
                SourceKind.Document,
                "test.skog:location/klubbhuset",
                DocumentMethods,
                "Anslag i Klubbhuset: Träningen för P12 flyttas till torsdag."),
            new(
                "bollsack",
                "test.skog:object/bollsack",
                "Bollsäcken",
                SourceKind.PhysicalItem,
                "test.skog:location/klubbhuset",
                ItemMethods,
                "En påse med nio fotbollar."),
        ],
        [
            new("britt", "Vad såg du vid stugan?", "test.skog:prop/bo-vid-stugan", "Jag såg en lastbil stå vid stugan vid tiotiden. Jag tror att det var Bo Wikners."),
            new("arne", "Vems bil stod vid stugan?", "test.skog:prop/lena-vid-stugan", "Lenas bil stod vid stugan. Jag är helt säker."),
            new("karin", "Vad har du hört om Elin?", "test.skog:prop/elin-ville-sluta", "Jag har hört att Elin tänkte lämna föreningen."),
            new("lena", "Var du vid stugan?", "test.skog:prop/lena-vid-stugan", "Det tänker jag inte svara på."),
        ],
        [
            new(
                "sammanfattning",
                "test.skog:archive/sammanfattning-forhor-britt",
                "Sammanfattning av förhör med Britt Öst",
                "Sammanfattning upprättad av utredningssekreterare. Vittnet uppger att hon vid tiotiden såg en lastbil stå vid stugan och tror att den tillhörde Bo Wikner.",
                "Ur förundersökningsregistret.",
                0),
            new("stold", "test.skog:archive/stold-klubbhuset-2001", "Stöld ur Klubbhuset 2001", "Några fotbollar och en kaffekokare försvann. Ingen misstänkt kunde pekas ut.", "Ur polisens arkiv.", 0),
            new("revision", "test.skog:archive/revisionsrapport-2012", "Revisionsrapport 2012", "Rapporten är begränsad till revisorer.", null, 0, "test.skog:access/revisor"),
            new("senare", "test.skog:archive/inbrott-omkladningsrum", "Inbrott i omklädningsrum", "Ärendet lades ned.", null, 400),
        ],
        "Bo Wikner tog sig till Klubbstugan med sin nyckel för att tysta Elin Backe efter att hon upptäckt de saknade verifikaten. Mötesprotokollet visar bara när han kom till mötet, inte när han lämnade det. Arne Falks uppgift om Lenas bil är en medveten lögn för att skydda Bo.");
}
