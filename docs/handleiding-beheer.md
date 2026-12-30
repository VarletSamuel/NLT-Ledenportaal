# Handleiding voor de hoofdtrainer en beheerders

Dit komt boven op de [handleiding voor trainers](handleiding-trainers.md).

De hoofdtrainer ziet alle leden, mag alles wijzigen en verwijderen, en maakt de rapporten. Trainers kunnen hun eigen invoer nog 24 uur verbeteren, zolang jij ze niet gewijzigd hebt. Een beheerder mag dat ook, en beheert daarnaast de gebruikers en het logboek.

## Inloggen in twee stappen

Omdat je alle leden kunt zien, vraagt het portaal naast je wachtwoord een code van je telefoon.

1. Bij de eerste keer inloggen toont het portaal een QR-code. Scan die met een authenticator-app, zoals Microsoft Authenticator, Google Authenticator of Wachtwoorden op je iPhone.
2. Je krijgt tien herstelcodes. Bewaar ze op een veilige plek, want je ziet ze maar één keer. Met zo'n code log je in als je je telefoon niet bij hebt.

Een nieuwe telefoon? Klik op je naam en kies **Andere telefoon** zolang je de oude nog hebt. Is de oude weg en heb je geen herstelcodes meer, dan zet een beheerder het inloggen in twee stappen opnieuw klaar.

## Beginnen met een leeg portaal

1. **Beheer > Seizoenen:** maak het huidige seizoen.
2. **Beheer > Gebruikers:** maak een account voor elke trainer.
3. **Beheer > Groepen:** maak de groepen en kies met **Trainers kiezen** wie ze traint.
4. **Beheer > Leden importeren:** lees de ledenlijst in.

De startpagina toont daarna wat nog ontbreekt: leden zonder groep, zonder toestemming voor gezondheidsgegevens of zonder e-mailadres.

### Leden importeren

1. Exporteer de ledenlijst uit SportEasy, of vul het voorbeeldbestand op de pagina in met Excel. Voornaam, achternaam en geboortedatum zijn verplicht.
2. Bewaar het bestand als **CSV UTF-8**.
3. Kies het bestand. Je ziet eerst een overzicht: wie nieuw is, wie er al in zit en waar een fout staat. Pas als je bevestigt, worden de leden toegevoegd.

De namen van de groepen moeten dezelfde zijn als in het portaal. Broers en zussen met dezelfde ouder hoef je niet te koppelen: het portaal herkent de ouder aan de naam en het e-mailadres. Je mag hetzelfde bestand gerust nog eens inlezen, want wie er al in zit, wordt niet dubbel toegevoegd.

## Een nieuw seizoen

1. Kies **Beheer > Seizoenen > Nieuw seizoen**. Laat **Groepen overnemen van** op het vorige seizoen staan. Trainers en leden komen dan mee, behalve wie gestopt is.
2. Ga naar **Beheer > Groepen** en pas aan wie van groep verandert. Kies bij de nieuwe groep **Leden toevoegen** en vink **Stop hun andere groepen op de dag ervoor** aan.

De groepen van vorige seizoenen blijven bewaard in de loopbaan van elk lid.

## Door het jaar

| Wat | Waar |
|---|---|
| Nieuw lid | **Leden > Nieuw lid**, daarna een groep, de ouders en de toestemming invullen |
| Lid verandert van groep | Open het lid, tabblad **Loopbaan**, **In een groep zetten** |
| Lid stopt | Tabblad **Gegevens**, potlood, **Gestopt op** invullen. Alles blijft bewaard |
| Start of einde van een traject | Tabblad **Traject**, **Beslissing toevoegen** |
| Fout in een test, wedstrijd of feedback | Klik op het potlood ernaast. Daar kun je ook verwijderen |

Wijzig je feedback van een trainer, dan blijft die trainer ze zien, ook met **Alleen hoofdtrainer**. Iets vertrouwelijks schrijf je dus beter in nieuwe feedback.

Vul de datum van de toestemming voor gezondheidsgegevens pas in als je ze schriftelijk hebt. Zie [privacy.md](privacy.md).

## Rapporten maken en mailen

1. Kies **Rapporten** (op een telefoon staat dat onder **Beheer**), daarna een groep en een lid.
2. Kies de periode en wat erin komt, en schrijf als je wilt een persoonlijk woordje. Met **Voorbeeld bekijken** zie je het rapport vooraf.
3. Kijk na voor wie het is. Is het lid 18 of ouder, dan staan de ouders niet aangevinkt.
4. Kies **PDF maken en mail openen**. De PDF staat dan bij je downloads, en je mailprogramma opent met de adressen, het onderwerp en de tekst al ingevuld.
5. Voeg de PDF toe als bijlage en verstuur de mail.
6. Kies **Volgende** voor het volgende lid van de groep.

Stap 5 moet je zelf doen, omdat een website geen bijlage aan je mailprogramma kan geven. Op een telefoon kan het ook met **Delen**: dan zit de PDF er al in, maar vul je de adressen zelf in.

De tekst van de mail pas je aan met **Standaardtekst van de mail**. Het portaal vult `{voornaam}`, `{naam}`, `{periode}` en `{afzender}` zelf in.

Alleen feedback die gedeeld mag worden, komt in het rapport. Elk rapport blijft bewaard op het tabblad **Rapporten** van het lid.

## Als een lid of ouder iets vraagt

Onderaan het tabblad **Gegevens** van het lid:

- **Alle gegevens downloaden** maakt een zip-bestand met alles wat het portaal over het lid bewaart, ook de interne feedback. Lees het na voor je het doorgeeft.
- **Lid volledig wissen** verwijdert alles, ook de rapporten en ouders zonder ander kind bij de club. Dit kan niet ongedaan gemaakt worden. Gebruik het alleen als het lid of een ouder er zelf om vraagt.

Meer hierover staat in [privacy.md](privacy.md).

## Alleen voor beheerders

**Gebruikers.** Maak met **Nieuwe gebruiker** een account en geef het tijdelijke wachtwoord persoonlijk of telefonisch door. Vertrekt een trainer, vink dan **Mag inloggen** uit. De testen en feedback van die trainer blijven bestaan.

**Hulp bij inloggen.** Klik bij de gebruiker op het potlood voor een nieuw tijdelijk wachtwoord of om het inloggen in twee stappen opnieuw in te stellen. Doe dat alleen als je zeker weet dat de vraag van die persoon zelf komt.

**Logboek.** Hier zie je wie wat gewijzigd heeft, en wanneer.

**Back-up.** Op de startpagina staat wanneer de laatste back-up gemaakt is. Is dat langer dan twee dagen geleden, kijk dan op de NAS na wat er scheelt.
