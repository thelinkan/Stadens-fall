# Stadens fall

**Ett svenskt kriminalmysterium där du leder utredningen, ställer frågorna och själv drar slutsatserna.**

Stadens fall är ett spelprojekt med målet att förena den logiska utmaningen i traditionella mordgåtor med en levande, utforskningsbar 3D-värld. Spelet utspelar sig i en fiktiv svensk stad i modern tid, där spelaren tar rollen som polisiär utredningsledare.

Projektet är i planeringsfasen. Funktionerna nedan beskriver den avsedda spelupplevelsen, inte ett färdigt spel.

## Spelidén

En utredning kan börja med ett mord eller ett försvinnande. Spelaren undersöker platser, söker efter bevis, förhör vittnen, begär information och leder arbetet tillsammans med kollegor som utredare, kriminaltekniker och rättsläkare.

Till skillnad från traditionella mordgåtor är spelaren inte begränsad till vad som står på papper eller till förutbestämda dialogalternativ. Målet är att kunna ställa egna frågor till stadens invånare, i både text och tal, och få svar utifrån deras kunskap, minnen, personlighet och vilja att samarbeta.

En utsaga behöver inte vara sann. Vittnen kan minnas fel, dölja information eller ljuga, även av skäl som inte har med brottet att göra. Bland relevanta ledtrådar finns också vardagliga föremål, ovidkommande uppgifter och villospår.

Spelaren ska själv:

- Undersöka brottsplatser och andra tillgängliga miljöer.
- Avgöra vilka föremål, dokument och uppgifter som behöver säkras.
- Förhöra människor, jämföra vittnesmål och pröva hypoteser.
- Delegera arbete, begära analyser och söka i polisens arkiv.
- Fatta beslut om exempelvis gripanden, husrannsakningar och efterlysningar.
- Identifiera gärningspersonen och överlämna en tillräckligt underbyggd utredning till åklagaren.

Utredningen kan lyckas, behöva kompletteras eller misslyckas. Den centrala ambitionen är att **spelaren ska känna att det är den själv som har löst mysteriet**.

## En stad som utvecklas

Stadens fall planeras som ett enspelarspel i tredjepersonsperspektiv med en halvöppen spelvärld. Staden börjar i liten skala och utökas successivt när nya mysterier tillkommer.

Platser återanvänds, nya kvarter och interiörer läggs till och invånarna har bostäder, arbeten och egna liv. Handgjorda karaktärer och miljöer kompletteras med procedurgenererade vardagsdetaljer. Stadens historia och spelarens tidigare utredningar följer med mellan fallen.

Mysterierna har författade berättelser och spelas i kronologisk ordning. Spelarens beslut kan få betydelse även i senare utredningar utan att förändra mysteriernas fastställda sanning.

Ledordet är hellre en mindre stad som känns levande än en stor stad som känns tom. Grafiken ska vara stiliserad och sammanhållen snarare än fotorealistisk.

## Teknik och utveckling

Den tekniska inriktningen är Godot som spelmotor, lokal AI för dialog och en datadriven arkitektur där stadens innehåll och de enskilda mysterierna kan utökas oberoende av spelmotorn. Exakta teknikval valideras under utvecklingens första etapper.

AI:n ska gestalta invånarna, inte hitta på nya brottsfakta eller lösa mysteriet åt spelaren.

Det första mysteriet ska introducera spelmekaniken på ett naturligt sätt och samtidigt fungera som en fullständig utredning. Därefter kan staden, utredningsmekaniken och antalet mysterier successivt växa.

Spelet utvecklas för svenska som enda spelarspråk. Den tekniska utvecklingsdokumentationen skrivs på engelska.

## Projektdokumentation

Den planerade utformningen och utvecklingsordningen beskrivs mer ingående i:

- [Speldesign](docs/game-design.md)
- [Utredningsmekanik](docs/investigation-design.md)
- [AI-design](docs/ai-design.md)
- [Teknisk arkitektur](docs/technical-architecture.md)
- [Utvecklingsplan](docs/development-roadmap.md)
