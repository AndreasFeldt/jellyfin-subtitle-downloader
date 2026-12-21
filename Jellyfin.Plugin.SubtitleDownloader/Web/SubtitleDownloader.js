(function () {
    'use strict';

    const SCRIPT_VERSION = (() => {
        try {
            return new URL(document.currentScript?.src || '', location.href).searchParams.get('v') || '';
        } catch (e) {
            return '';
        }
    })();


    // =========================================================
    // Translations: follows the Jellyfin display language (<html lang>), falls back to English
    // =========================================================
    const I18N = {
        en: {
            savedTitle: 'Saved subtitles', savedTip: 'Subtitles this plugin has saved next to the video', deleteSub: 'Delete', confirmDelete: 'Delete?', deleteTip: 'Delete {name} from the server', subtitleDeleted: 'Subtitle deleted', deleteFailed: 'Could not delete the subtitle', noSearchPermission: 'You may not search for subtitles', noSearchPermissionText: 'Searching requires permission to manage subtitles. Ask an administrator.',
            detailEpisode: 'Search subtitles', detailSeason: 'Subtitles for the whole season',
            wholeSeason: 'Whole season', wholeSeasonTip: 'Download subtitles for every episode in this season', seasonTitle: 'Season {season}', seasonIntro: 'Downloads the best match for every episode that has no subtitle in the chosen language. Episodes that already have one are skipped. It keeps running if you close this window.', seasonLanguage: 'Language', seasonFiltersNote: 'Your filters are used: {filters}.', seasonQuotaNote: 'OpenSubtitles counts every episode against your daily downloads. SubDL season packs are downloaded once for the whole season.', seasonStart: 'Download season', back: 'Back', backToResults: 'Back to results', cancel: 'Stop', seasonProgress: '{n} of {m} episodes handled', seasonSummary: '{done} downloaded, {skipped} already had one, {failed} not found', seasonDone: 'Done', seasonCancelled: 'Stopped', seasonWaiting: 'Waiting', seasonWorking: 'Searching…', seasonReused: 'Already downloaded, reused', seasonHasSub: 'Already has a subtitle', seasonNotFound: 'No subtitle found', seasonFailed: 'Could not start the season download',
            seasonPack: 'Season pack', seasonPackTip: 'Subtitles for a whole season. Only the episode you are watching is taken from it.',
            downloaded: 'Downloaded', downloadedTip: 'Already saved next to the video. Using it again does not download it a second time.', use: 'Use', usingExisting: 'Using the subtitle that was already downloaded',
            chipBest: 'Best matches', chipNoSdh: 'No SDH', chipNoSdhTip: 'Hide subtitles for the deaf and hard of hearing', chipNoForced: 'No forced', chipNoForcedTip: 'Hide forced (foreign parts only) subtitles', providerTip: 'Show results from {name}', noFilterMatch: 'Nothing matches the filters', noFilterMatchText: 'Change or clear the filters to see all results.', clearFilters: 'Clear filters',
            allLanguages: 'All languages', osdButton: 'Search & download subtitles', activeVideo: 'Active video',
            nothingPlaying: 'Nothing is playing', nothingPlayingText: 'Could not detect the current media item.',
            searching: 'Searching…', searchFailed: 'Search failed',
            noSubs: 'No subtitles found', noSubsText: 'Try other languages or adjust the title.',
            noPermission: 'You can search, but downloading requires permission to manage subtitles. Ask an administrator.',
            count1: '{n} subtitle', countN: '{n} subtitles', countFiltered: '{n} of {m} subtitles',
            download: 'Download', downloading: 'Downloading…', downloadFailed: 'Download failed', applied: 'Applied',
            subtitleDownloaded: 'Subtitle downloaded', retry: 'Retry', subtitleOn: 'Subtitle on: {name}',
            title: 'Download subtitles', close: 'Close (Esc)', closeAria: 'Close', searchPlaceholder: 'Search by title',
            subtitleLanguages: 'Subtitle languages', search: 'Search',
            bestMatches: 'Best matches only', bestMatchesTip: 'Only show subtitles whose file hash or release matches your video',
            perfectSync: 'Perfect sync', perfectSyncTip: 'File hash matches your video',
            releaseMatch: 'Release match', releaseMatchTip: 'Same release group and source as your file',
            sameSource: 'Same source', sameSourceTip: 'Same kind of source as your file (e.g. BluRay or the same streaming service). Timing often fits, but not always.',
            sdhTip: 'For the deaf and hard of hearing', forced: 'Forced', forcedTip: 'Forced (foreign parts only)'
        },
        sv: {
            savedTitle: 'Sparade undertexter', savedTip: 'Undertexter som pluginet har sparat bredvid videon', deleteSub: 'Ta bort', confirmDelete: 'Ta bort?', deleteTip: 'Ta bort {name} från servern', subtitleDeleted: 'Undertexten togs bort', deleteFailed: 'Kunde inte ta bort undertexten', noSearchPermission: 'Du får inte söka efter undertexter', noSearchPermissionText: 'Sökning kräver behörighet att hantera undertexter. Fråga en administratör.',
            detailEpisode: 'Sök undertexter', detailSeason: 'Undertexter för hela säsongen',
            wholeSeason: 'Hela säsongen', wholeSeasonTip: 'Ladda ner undertexter till alla avsnitt i säsongen', seasonTitle: 'Säsong {season}', seasonIntro: 'Laddar ner bästa träffen till varje avsnitt som saknar undertext på valt språk. Avsnitt som redan har en hoppas över. Det fortsätter även om du stänger fönstret.', seasonLanguage: 'Språk', seasonFiltersNote: 'Dina filter används: {filters}.', seasonQuotaNote: 'OpenSubtitles räknar varje avsnitt mot dina nedladdningar per dag. Säsongspaket från SubDL laddas ner en gång för hela säsongen.', seasonStart: 'Ladda ner säsongen', back: 'Tillbaka', backToResults: 'Tillbaka till resultaten', cancel: 'Stoppa', seasonProgress: '{n} av {m} avsnitt klara', seasonSummary: '{done} nedladdade, {skipped} hade redan, {failed} hittades inte', seasonDone: 'Klart', seasonCancelled: 'Stoppad', seasonWaiting: 'Väntar', seasonWorking: 'Söker…', seasonReused: 'Redan nedladdad, återanvänd', seasonHasSub: 'Har redan undertext', seasonNotFound: 'Ingen undertext hittades', seasonFailed: 'Kunde inte starta nedladdningen av säsongen',
            seasonPack: 'Säsongspaket', seasonPackTip: 'Undertexter för en hel säsong. Bara avsnittet du tittar på plockas ut.',
            downloaded: 'Nedladdad', downloadedTip: 'Finns redan sparad bredvid videon. Används den igen laddas den inte ner en gång till.', use: 'Använd', usingExisting: 'Använder undertexten som redan var nedladdad',
            chipBest: 'Bästa träffar', chipNoSdh: 'Utan SDH', chipNoSdhTip: 'Dölj undertexter för döva och hörselskadade', chipNoForced: 'Utan tvingade', chipNoForcedTip: 'Dölj tvingade undertexter (bara främmande språk)', providerTip: 'Visa resultat från {name}', noFilterMatch: 'Inget matchar filtren', noFilterMatchText: 'Ändra eller rensa filtren för att se alla resultat.', clearFilters: 'Rensa filter',
            allLanguages: 'Alla språk', osdButton: 'Sök och ladda ner undertexter', activeVideo: 'Aktuell video',
            nothingPlaying: 'Inget spelas', nothingPlayingText: 'Kunde inte hitta det som spelas just nu.',
            searching: 'Söker…', searchFailed: 'Sökningen misslyckades',
            noSubs: 'Inga undertexter hittades', noSubsText: 'Prova andra språk eller ändra titeln.',
            noPermission: 'Du kan söka, men nedladdning kräver behörighet att hantera undertexter. Fråga en administratör.',
            count1: '{n} undertext', countN: '{n} undertexter', countFiltered: '{n} av {m} undertexter',
            download: 'Ladda ner', downloading: 'Laddar ner…', downloadFailed: 'Nedladdningen misslyckades', applied: 'Tillagd',
            subtitleDownloaded: 'Undertext nedladdad', retry: 'Försök igen', subtitleOn: 'Undertext på: {name}',
            title: 'Ladda ner undertexter', close: 'Stäng (Esc)', closeAria: 'Stäng', searchPlaceholder: 'Sök på titel',
            subtitleLanguages: 'Undertextspråk', search: 'Sök',
            bestMatches: 'Bara bästa träffar', bestMatchesTip: 'Visa bara undertexter vars hash eller release matchar din video',
            perfectSync: 'Perfekt synk', perfectSyncTip: 'Filens hash matchar din video',
            releaseMatch: 'Samma release', releaseMatchTip: 'Samma releasegrupp och källa som din fil',
            sameSource: 'Samma källa', sameSourceTip: 'Samma typ av källa som din fil (t.ex. BluRay eller samma streamingtjänst). Synken passar ofta, men inte alltid.',
            sdhTip: 'För döva och hörselskadade', forced: 'Tvingad', forcedTip: 'Tvingad (bara främmande språk)'
        },
        da: {
            savedTitle: 'Gemte undertekster', savedTip: 'Undertekster, som pluginet har gemt ved siden af videoen', deleteSub: 'Slet', confirmDelete: 'Slet?', deleteTip: 'Slet {name} fra serveren', subtitleDeleted: 'Underteksten blev slettet', deleteFailed: 'Kunne ikke slette underteksten', noSearchPermission: 'Du må ikke søge efter undertekster', noSearchPermissionText: 'Søgning kræver tilladelse til at administrere undertekster. Spørg en administrator.',
            detailEpisode: 'Søg undertekster', detailSeason: 'Undertekster til hele sæsonen',
            wholeSeason: 'Hele sæsonen', wholeSeasonTip: 'Download undertekster til alle episoder i sæsonen', seasonTitle: 'Sæson {season}', seasonIntro: 'Downloader det bedste match til hver episode uden undertekst på det valgte sprog. Episoder, der allerede har en, springes over. Det fortsætter, selv om du lukker vinduet.', seasonLanguage: 'Sprog', seasonFiltersNote: 'Dine filtre bruges: {filters}.', seasonQuotaNote: 'OpenSubtitles tæller hver episode med i dine daglige downloads. Sæsonpakker fra SubDL downloades én gang for hele sæsonen.', seasonStart: 'Download sæsonen', back: 'Tilbage', backToResults: 'Tilbage til resultaterne', cancel: 'Stop', seasonProgress: '{n} af {m} episoder færdige', seasonSummary: '{done} downloadet, {skipped} havde allerede, {failed} ikke fundet', seasonDone: 'Færdig', seasonCancelled: 'Stoppet', seasonWaiting: 'Venter', seasonWorking: 'Søger…', seasonReused: 'Allerede downloadet, genbrugt', seasonHasSub: 'Har allerede undertekst', seasonNotFound: 'Ingen undertekst fundet', seasonFailed: 'Kunne ikke starte download af sæsonen',
            seasonPack: 'Sæsonpakke', seasonPackTip: 'Undertekster til en hel sæson. Kun episoden, du ser, tages ud.',
            downloaded: 'Downloadet', downloadedTip: 'Er allerede gemt ved siden af videoen. Bruges den igen, downloades den ikke en gang til.', use: 'Brug', usingExisting: 'Bruger underteksten, der allerede var downloadet',
            chipBest: 'Bedste match', chipNoSdh: 'Uden SDH', chipNoSdhTip: 'Skjul undertekster for døve og hørehæmmede', chipNoForced: 'Uden tvungne', chipNoForcedTip: 'Skjul tvungne undertekster (kun fremmedsprog)', providerTip: 'Vis resultater fra {name}', noFilterMatch: 'Intet matcher filtrene', noFilterMatchText: 'Ret eller ryd filtrene for at se alle resultater.', clearFilters: 'Ryd filtre',
            allLanguages: 'Alle sprog', osdButton: 'Søg og download undertekster', activeVideo: 'Aktiv video',
            nothingPlaying: 'Intet afspilles', nothingPlayingText: 'Kunne ikke finde det, der afspilles.',
            searching: 'Søger…', searchFailed: 'Søgningen mislykkedes',
            noSubs: 'Ingen undertekster fundet', noSubsText: 'Prøv andre sprog eller ret titlen.',
            noPermission: 'Du kan søge, men download kræver tilladelse til at administrere undertekster. Spørg en administrator.',
            count1: '{n} undertekst', countN: '{n} undertekster', countFiltered: '{n} af {m} undertekster',
            download: 'Download', downloading: 'Downloader…', downloadFailed: 'Download mislykkedes', applied: 'Tilføjet',
            subtitleDownloaded: 'Undertekst downloadet', retry: 'Prøv igen', subtitleOn: 'Undertekst slået til: {name}',
            title: 'Download undertekster', close: 'Luk (Esc)', closeAria: 'Luk', searchPlaceholder: 'Søg efter titel',
            subtitleLanguages: 'Undertekstsprog', search: 'Søg',
            bestMatches: 'Kun bedste match', bestMatchesTip: 'Vis kun undertekster, hvis hash eller release matcher din video',
            perfectSync: 'Perfekt synk', perfectSyncTip: 'Filens hash matcher din video',
            releaseMatch: 'Samme release', releaseMatchTip: 'Samme releasegruppe og kilde som din fil',
            sameSource: 'Samme kilde', sameSourceTip: 'Samme type kilde som din fil (f.eks. BluRay eller samme streamingtjeneste). Timingen passer ofte, men ikke altid.',
            sdhTip: 'For døve og hørehæmmede', forced: 'Tvungen', forcedTip: 'Tvungen (kun fremmedsprog)'
        },
        no: {
            savedTitle: 'Lagrede undertekster', savedTip: 'Undertekster som programtillegget har lagret ved siden av videoen', deleteSub: 'Slett', confirmDelete: 'Slette?', deleteTip: 'Slett {name} fra serveren', subtitleDeleted: 'Underteksten ble slettet', deleteFailed: 'Kunne ikke slette underteksten', noSearchPermission: 'Du kan ikke søke etter undertekster', noSearchPermissionText: 'Søk krever tillatelse til å administrere undertekster. Spør en administrator.',
            detailEpisode: 'Søk etter undertekster', detailSeason: 'Undertekster for hele sesongen',
            wholeSeason: 'Hele sesongen', wholeSeasonTip: 'Last ned undertekster til alle episoder i sesongen', seasonTitle: 'Sesong {season}', seasonIntro: 'Laster ned beste treff til hver episode som mangler undertekst på valgt språk. Episoder som allerede har en, hoppes over. Det fortsetter selv om du lukker vinduet.', seasonLanguage: 'Språk', seasonFiltersNote: 'Filtrene dine brukes: {filters}.', seasonQuotaNote: 'OpenSubtitles teller hver episode mot dine daglige nedlastinger. Sesongpakker fra SubDL lastes ned én gang for hele sesongen.', seasonStart: 'Last ned sesongen', back: 'Tilbake', backToResults: 'Tilbake til resultatene', cancel: 'Stopp', seasonProgress: '{n} av {m} episoder ferdige', seasonSummary: '{done} lastet ned, {skipped} hadde allerede, {failed} ikke funnet', seasonDone: 'Ferdig', seasonCancelled: 'Stoppet', seasonWaiting: 'Venter', seasonWorking: 'Søker…', seasonReused: 'Allerede lastet ned, gjenbrukt', seasonHasSub: 'Har allerede undertekst', seasonNotFound: 'Fant ingen undertekst', seasonFailed: 'Kunne ikke starte nedlastingen av sesongen',
            seasonPack: 'Sesongpakke', seasonPackTip: 'Undertekster for en hel sesong. Bare episoden du ser på, hentes ut.',
            downloaded: 'Lastet ned', downloadedTip: 'Er allerede lagret ved siden av videoen. Brukes den igjen, lastes den ikke ned på nytt.', use: 'Bruk', usingExisting: 'Bruker underteksten som allerede var lastet ned',
            chipBest: 'Beste treff', chipNoSdh: 'Uten SDH', chipNoSdhTip: 'Skjul undertekster for døve og hørselshemmede', chipNoForced: 'Uten tvungne', chipNoForcedTip: 'Skjul tvungne undertekster (kun fremmedspråk)', providerTip: 'Vis resultater fra {name}', noFilterMatch: 'Ingenting samsvarer med filtrene', noFilterMatchText: 'Endre eller fjern filtrene for å se alle resultater.', clearFilters: 'Fjern filtre',
            allLanguages: 'Alle språk', osdButton: 'Søk og last ned undertekster', activeVideo: 'Aktiv video',
            nothingPlaying: 'Ingenting spilles', nothingPlayingText: 'Fant ikke det som spilles nå.',
            searching: 'Søker…', searchFailed: 'Søket mislyktes',
            noSubs: 'Fant ingen undertekster', noSubsText: 'Prøv andre språk eller endre tittelen.',
            noPermission: 'Du kan søke, men nedlasting krever tillatelse til å administrere undertekster. Spør en administrator.',
            count1: '{n} undertekst', countN: '{n} undertekster', countFiltered: '{n} av {m} undertekster',
            download: 'Last ned', downloading: 'Laster ned…', downloadFailed: 'Nedlastingen mislyktes', applied: 'Lagt til',
            subtitleDownloaded: 'Undertekst lastet ned', retry: 'Prøv igjen', subtitleOn: 'Undertekst på: {name}',
            title: 'Last ned undertekster', close: 'Lukk (Esc)', closeAria: 'Lukk', searchPlaceholder: 'Søk etter tittel',
            subtitleLanguages: 'Undertekstspråk', search: 'Søk',
            bestMatches: 'Bare beste treff', bestMatchesTip: 'Vis bare undertekster der hash eller release samsvarer med videoen',
            perfectSync: 'Perfekt synk', perfectSyncTip: 'Filens hash samsvarer med videoen',
            releaseMatch: 'Samme release', releaseMatchTip: 'Samme releasegruppe og kilde som filen din',
            sameSource: 'Samme kilde', sameSourceTip: 'Samme type kilde som filen din (f.eks. BluRay eller samme strømmetjeneste). Timingen passer ofte, men ikke alltid.',
            sdhTip: 'For døve og hørselshemmede', forced: 'Tvunget', forcedTip: 'Tvunget (kun fremmedspråk)'
        },
        de: {
            savedTitle: 'Gespeicherte Untertitel', savedTip: 'Untertitel, die das Plugin neben dem Video gespeichert hat', deleteSub: 'Löschen', confirmDelete: 'Löschen?', deleteTip: '{name} vom Server löschen', subtitleDeleted: 'Untertitel gelöscht', deleteFailed: 'Der Untertitel konnte nicht gelöscht werden', noSearchPermission: 'Du darfst nicht nach Untertiteln suchen', noSearchPermissionText: 'Für die Suche brauchst du die Berechtigung zur Untertitelverwaltung. Frag einen Administrator.',
            detailEpisode: 'Untertitel suchen', detailSeason: 'Untertitel für die ganze Staffel',
            wholeSeason: 'Ganze Staffel', wholeSeasonTip: 'Untertitel für alle Folgen dieser Staffel herunterladen', seasonTitle: 'Staffel {season}', seasonIntro: 'Lädt für jede Folge ohne Untertitel in der gewählten Sprache den besten Treffer. Folgen, die schon einen haben, werden übersprungen. Es läuft weiter, auch wenn du das Fenster schließt.', seasonLanguage: 'Sprache', seasonFiltersNote: 'Deine Filter werden verwendet: {filters}.', seasonQuotaNote: 'OpenSubtitles zählt jede Folge gegen deine täglichen Downloads. Staffelpakete von SubDL werden einmal für die ganze Staffel geladen.', seasonStart: 'Staffel herunterladen', back: 'Zurück', backToResults: 'Zurück zu den Ergebnissen', cancel: 'Stoppen', seasonProgress: '{n} von {m} Folgen erledigt', seasonSummary: '{done} heruntergeladen, {skipped} hatten schon einen, {failed} nicht gefunden', seasonDone: 'Fertig', seasonCancelled: 'Gestoppt', seasonWaiting: 'Wartet', seasonWorking: 'Suche…', seasonReused: 'Schon heruntergeladen, wiederverwendet', seasonHasSub: 'Hat schon einen Untertitel', seasonNotFound: 'Kein Untertitel gefunden', seasonFailed: 'Der Staffel-Download konnte nicht gestartet werden',
            seasonPack: 'Staffelpaket', seasonPackTip: 'Untertitel für eine ganze Staffel. Nur die Folge, die du gerade schaust, wird daraus genommen.',
            downloaded: 'Heruntergeladen', downloadedTip: 'Bereits neben dem Video gespeichert. Erneutes Verwenden lädt sie nicht noch einmal herunter.', use: 'Verwenden', usingExisting: 'Verwende den bereits heruntergeladenen Untertitel',
            chipBest: 'Beste Treffer', chipNoSdh: 'Ohne SDH', chipNoSdhTip: 'Untertitel für Gehörlose und Hörgeschädigte ausblenden', chipNoForced: 'Ohne erzwungene', chipNoForcedTip: 'Erzwungene Untertitel (nur fremdsprachige Stellen) ausblenden', providerTip: 'Ergebnisse von {name} anzeigen', noFilterMatch: 'Nichts passt zu den Filtern', noFilterMatchText: 'Ändere oder entferne die Filter, um alle Ergebnisse zu sehen.', clearFilters: 'Filter zurücksetzen',
            allLanguages: 'Alle Sprachen', osdButton: 'Untertitel suchen und herunterladen', activeVideo: 'Aktuelles Video',
            nothingPlaying: 'Es wird nichts abgespielt', nothingPlayingText: 'Das aktuelle Medium wurde nicht erkannt.',
            searching: 'Suche…', searchFailed: 'Suche fehlgeschlagen',
            noSubs: 'Keine Untertitel gefunden', noSubsText: 'Versuche andere Sprachen oder passe den Titel an.',
            noPermission: 'Du kannst suchen, aber zum Herunterladen brauchst du die Berechtigung zur Untertitelverwaltung. Frag einen Administrator.',
            count1: '{n} Untertitel', countN: '{n} Untertitel', countFiltered: '{n} von {m} Untertiteln',
            download: 'Herunterladen', downloading: 'Lädt…', downloadFailed: 'Download fehlgeschlagen', applied: 'Hinzugefügt',
            subtitleDownloaded: 'Untertitel heruntergeladen', retry: 'Erneut versuchen', subtitleOn: 'Untertitel an: {name}',
            title: 'Untertitel herunterladen', close: 'Schließen (Esc)', closeAria: 'Schließen', searchPlaceholder: 'Nach Titel suchen',
            subtitleLanguages: 'Untertitelsprachen', search: 'Suchen',
            bestMatches: 'Nur beste Treffer', bestMatchesTip: 'Nur Untertitel zeigen, deren Hash oder Release zu deinem Video passt',
            perfectSync: 'Perfekt synchron', perfectSyncTip: 'Der Datei-Hash passt zu deinem Video',
            releaseMatch: 'Gleiches Release', releaseMatchTip: 'Gleiche Release-Gruppe und Quelle wie deine Datei',
            sameSource: 'Gleiche Quelle', sameSourceTip: 'Gleiche Art von Quelle wie deine Datei (z. B. BluRay oder derselbe Streamingdienst). Das Timing passt oft, aber nicht immer.',
            sdhTip: 'Für Gehörlose und Hörgeschädigte', forced: 'Erzwungen', forcedTip: 'Erzwungen (nur fremdsprachige Stellen)'
        },
        fi: {
            savedTitle: 'Tallennetut tekstitykset', savedTip: 'Tekstitykset, jotka lisäosa on tallentanut videon viereen', deleteSub: 'Poista', confirmDelete: 'Poistetaanko?', deleteTip: 'Poista {name} palvelimelta', subtitleDeleted: 'Tekstitys poistettu', deleteFailed: 'Tekstitystä ei voitu poistaa', noSearchPermission: 'Et voi hakea tekstityksiä', noSearchPermissionText: 'Hakeminen vaatii oikeuden hallita tekstityksiä. Kysy ylläpitäjältä.',
            detailEpisode: 'Hae tekstityksiä', detailSeason: 'Tekstitykset koko kaudelle',
            wholeSeason: 'Koko kausi', wholeSeasonTip: 'Lataa tekstitykset kauden kaikkiin jaksoihin', seasonTitle: 'Kausi {season}', seasonIntro: 'Lataa parhaan osuman jokaiseen jaksoon, jolta puuttuu tekstitys valitulla kielellä. Jaksot, joilla se jo on, ohitetaan. Lataus jatkuu, vaikka suljet ikkunan.', seasonLanguage: 'Kieli', seasonFiltersNote: 'Suodattimiasi käytetään: {filters}.', seasonQuotaNote: 'OpenSubtitles laskee jokaisen jakson päivittäisiin latauksiisi. SubDL:n kausipaketit ladataan kerran koko kaudelle.', seasonStart: 'Lataa kausi', back: 'Takaisin', backToResults: 'Takaisin tuloksiin', cancel: 'Pysäytä', seasonProgress: '{n}/{m} jaksoa käsitelty', seasonSummary: '{done} ladattu, {skipped} oli jo, {failed} ei löytynyt', seasonDone: 'Valmis', seasonCancelled: 'Pysäytetty', seasonWaiting: 'Odottaa', seasonWorking: 'Haetaan…', seasonReused: 'Jo ladattu, käytetty uudelleen', seasonHasSub: 'Tekstitys on jo olemassa', seasonNotFound: 'Tekstitystä ei löytynyt', seasonFailed: 'Kauden latausta ei voitu aloittaa',
            seasonPack: 'Kausipaketti', seasonPackTip: 'Tekstitykset koko kaudelle. Siitä otetaan vain jakso, jota katsot.',
            downloaded: 'Ladattu', downloadedTip: 'Tallennettu jo videon viereen. Uudelleenkäyttö ei lataa sitä uudestaan.', use: 'Käytä', usingExisting: 'Käytetään jo ladattua tekstitystä',
            chipBest: 'Parhaat osumat', chipNoSdh: 'Ei SDH', chipNoSdhTip: 'Piilota kuuroille ja huonokuuloisille tarkoitetut tekstitykset', chipNoForced: 'Ei pakotettuja', chipNoForcedTip: 'Piilota pakotetut tekstitykset (vain vieraskieliset kohdat)', providerTip: 'Näytä tulokset lähteestä {name}', noFilterMatch: 'Mikään ei vastaa suodattimia', noFilterMatchText: 'Muuta tai tyhjennä suodattimet nähdäksesi kaikki tulokset.', clearFilters: 'Tyhjennä suodattimet',
            allLanguages: 'Kaikki kielet', osdButton: 'Hae ja lataa tekstityksiä', activeVideo: 'Toistettava video',
            nothingPlaying: 'Mitään ei toisteta', nothingPlayingText: 'Toistettavaa kohdetta ei tunnistettu.',
            searching: 'Haetaan…', searchFailed: 'Haku epäonnistui',
            noSubs: 'Tekstityksiä ei löytynyt', noSubsText: 'Kokeile muita kieliä tai muokkaa nimeä.',
            noPermission: 'Voit hakea, mutta lataaminen vaatii oikeuden hallita tekstityksiä. Kysy ylläpitäjältä.',
            count1: '{n} tekstitys', countN: '{n} tekstitystä', countFiltered: '{n}/{m} tekstitystä',
            download: 'Lataa', downloading: 'Ladataan…', downloadFailed: 'Lataus epäonnistui', applied: 'Lisätty',
            subtitleDownloaded: 'Tekstitys ladattu', retry: 'Yritä uudelleen', subtitleOn: 'Tekstitys päällä: {name}',
            title: 'Lataa tekstityksiä', close: 'Sulje (Esc)', closeAria: 'Sulje', searchPlaceholder: 'Hae nimellä',
            subtitleLanguages: 'Tekstityskielet', search: 'Hae',
            bestMatches: 'Vain parhaat osumat', bestMatchesTip: 'Näytä vain tekstitykset, joiden hash tai julkaisu vastaa videotasi',
            perfectSync: 'Täydellinen synkka', perfectSyncTip: 'Tiedoston hash vastaa videotasi',
            releaseMatch: 'Sama julkaisu', releaseMatchTip: 'Sama julkaisuryhmä ja lähde kuin tiedostossasi',
            sameSource: 'Sama lähde', sameSourceTip: 'Samanlainen lähde kuin tiedostossasi (esim. BluRay tai sama suoratoistopalvelu). Ajoitus sopii usein, mutta ei aina.',
            sdhTip: 'Kuuroille ja huonokuuloisille', forced: 'Pakotettu', forcedTip: 'Pakotettu (vain vieraskieliset kohdat)'
        }
    };

    function uiLanguage() {
        const candidates = [document.documentElement.getAttribute('lang'), ...(navigator.languages || [navigator.language])];
        for (const c of candidates) {
            if (!c) continue;
            let base = String(c).toLowerCase().split(/[-_]/)[0];
            if (base === 'nb' || base === 'nn') base = 'no';
            if (I18N[base]) return base;
        }
        return 'en';
    }

    function t(key, vars) {
        const lang = uiLanguage();
        let text = (I18N[lang] && I18N[lang][key]) || I18N.en[key] || key;
        if (vars) {
            Object.keys(vars).forEach(k => { text = text.split(`{${k}}`).join(String(vars[k])); });
        }
        return text;
    }

    console.log('[SubtitleDownloader] In-player script initializing...');

    // Inject CSS stylesheet into page
    if (!document.getElementById('subdl-injected-style')) {
        const link = document.createElement('link');
        link.id = 'subdl-injected-style';
        link.rel = 'stylesheet';
        // Same version tag as the script, so a plugin update also replaces cached CSS
        const href = (window.ApiClient ? window.ApiClient.getUrl('SubtitleDownloader/ClientStyle') : '../SubtitleDownloader/ClientStyle');
        link.href = SCRIPT_VERSION ? `${href}${href.includes('?') ? '&' : '?'}v=${encodeURIComponent(SCRIPT_VERSION)}` : href;
        document.head.appendChild(link);
    }

    // Fallback list; the full list is loaded from the server (SubtitleDownloader/Languages).
    let SUPPORTED_LANGUAGES = [
        { code: 'en', threeLetter: 'eng', name: 'English' },
        { code: 'sv', threeLetter: 'swe', name: 'Swedish / Svenska' },
        { code: 'no', threeLetter: 'nor', name: 'Norwegian / Norsk' },
        { code: 'da', threeLetter: 'dan', name: 'Danish / Dansk' },
        { code: 'fi', threeLetter: 'fin', name: 'Finnish / Suomi' },
        { code: 'de', threeLetter: 'ger', name: 'German / Deutsch' },
        { code: 'fr', threeLetter: 'fre', name: 'French / Français' },
        { code: 'es', threeLetter: 'spa', name: 'Spanish / Español' }
    ];
    let languagesLoaded = false;
    let serverDefaultLanguages = [];
    let canDownload = true;
    let canSearch = true;
    let canDelete = false;
    let savedSubtitles = [];
    let cachedSearchErrors = [];
    let selectedLanguages = null; // array of codes; empty array = all languages

    const LANG_STORAGE_KEY = 'subdl_preferred_langs';
    const FILTER_STORAGE_KEY = 'subdl_filters';

    // best: only hash/release matches; noSdh / noForced: hide those; hiddenProviders: provider names to hide
    // Until the user changes a filter, the administrator's defaults (hide SDH / forced) apply
    let filtersSaved = false;
    let filters = loadFilters();

    function loadFilters() {
        const defaults = { best: false, noSdh: false, noForced: false, hiddenProviders: [] };
        try {
            const saved = JSON.parse(localStorage.getItem(FILTER_STORAGE_KEY) || 'null');
            if (saved && typeof saved === 'object') {
                filtersSaved = true;
                return {
                    best: !!saved.best,
                    noSdh: !!saved.noSdh,
                    noForced: !!saved.noForced,
                    hiddenProviders: Array.isArray(saved.hiddenProviders) ? saved.hiddenProviders.map(String) : []
                };
            }
        } catch (e) {}
        return defaults;
    }

    function saveFilters() {
        filtersSaved = true;
        try {
            localStorage.setItem(FILTER_STORAGE_KEY, JSON.stringify(filters));
        } catch (e) {}
    }

    function filtersActive() {
        return filters.best || filters.noSdh || filters.noForced || filters.hiddenProviders.length > 0;
    }

    function applyFilters(results) {
        return results.filter(r =>
            (!filters.best || r.IsHashMatch || r.IsReleaseMatch) &&
            (!filters.noSdh || !r.HearingImpaired) &&
            (!filters.noForced || !r.Forced) &&
            !filters.hiddenProviders.includes(String(r.Provider || '')));
    }

    function renderFilterChips(results) {
        const box = document.getElementById('subdlChips');
        if (!box) return;
        const providers = [...new Set((results || []).map(r => String(r.Provider || '')).filter(Boolean))];
        const chip = (key, label, tip, pressed, extra = '') => `
            <button type="button" class="subdl-chip" data-filter="${escapeHtml(key)}" aria-pressed="${pressed}" title="${escapeHtml(tip)}">
                ${extra}<span>${escapeHtml(label)}</span>
            </button>`;
        let html =
            chip('best', t('chipBest'), t('bestMatchesTip'), filters.best) +
            chip('noSdh', t('chipNoSdh'), t('chipNoSdhTip'), filters.noSdh) +
            chip('noForced', t('chipNoForced'), t('chipNoForcedTip'), filters.noForced);
        // Provider chips only help when results come from more than one source
        if (providers.length > 1) {
            html += '<span class="subdl-chip-sep" aria-hidden="true"></span>' + providers.map(name => {
                let cls = 'provider-os';
                if (name.toLowerCase().includes('subdl')) cls = 'provider-subdl';
                else if (name.toLowerCase().includes('jellyfin')) cls = 'provider-jf';
                return chip(`provider:${name}`, name, t('providerTip', { name }), !filters.hiddenProviders.includes(name),
                    `<span class="subdl-provider-dot ${cls}"></span>`);
            }).join('');
        }
        box.innerHTML = html;
    }

    function onChipClick(e) {
        if (seasonView) return;
        const btn = e.target.closest && e.target.closest('[data-filter]');
        if (!btn) return;
        e.stopPropagation();
        const key = btn.getAttribute('data-filter');
        if (key === 'clear') {
            filters = { best: false, noSdh: false, noForced: false, hiddenProviders: [] };
        } else if (key.startsWith('provider:')) {
            const name = key.slice('provider:'.length);
            filters.hiddenProviders = filters.hiddenProviders.includes(name)
                ? filters.hiddenProviders.filter(p => p !== name)
                : [...filters.hiddenProviders, name];
        } else if (key in filters) {
            filters[key] = !filters[key];
        }
        saveFilters();
        renderResults(cachedSearchResults);
    }

    // One request at a time, and after a failure (e.g. not signed in yet) not again for a few seconds
    let languagesRequest = null;
    let languagesRetryAt = 0;

    function loadLanguages() {
        if (languagesLoaded || !window.ApiClient) return Promise.resolve();
        if (languagesRequest) return languagesRequest;
        if (Date.now() < languagesRetryAt) return Promise.resolve();
        languagesRequest = fetchLanguages().finally(() => {
            languagesRequest = null;
            if (!languagesLoaded) languagesRetryAt = Date.now() + 10000;
        });
        return languagesRequest;
    }

    async function fetchLanguages() {
        try {
            const response = await window.ApiClient.ajax({
                type: 'GET',
                url: window.ApiClient.getUrl('SubtitleDownloader/Languages'),
                dataType: 'json'
            });
            const list = Array.isArray(response) ? response : response?.languages;
            if (Array.isArray(response?.defaults)) {
                serverDefaultLanguages = response.defaults;
            }
            if (response && response.canDownload === false) {
                canDownload = false;
            }
            if (response && response.canSearch === false) {
                canSearch = false;
                document.getElementById('btnSubtitleDownloader')?.remove();
            }
            canDelete = response?.canDelete === true;
            if (!filtersSaved && response?.defaultFilters) {
                filters.noSdh = response.defaultFilters.noSdh === true;
                filters.noForced = response.defaultFilters.noForced === true;
            }
            if (Array.isArray(list) && list.length > 0) {
                SUPPORTED_LANGUAGES = list.map(l => ({ code: l.code, threeLetter: l.threeLetter, name: l.name }));
            }
            languagesLoaded = true;
        } catch (e) {
            console.warn('[SubtitleDownloader] Could not load language list, using fallback:', e);
        }
    }

    function findLanguage(code) {
        if (!code) return null;
        const c = String(code).toLowerCase();
        return SUPPORTED_LANGUAGES.find(l => l.code === c || l.threeLetter === c) || null;
    }

    // Saved choice > Jellyfin user's subtitle language preference (+ English) > server default > English
    async function resolveDefaultLanguages() {
        try {
            const saved = JSON.parse(localStorage.getItem(LANG_STORAGE_KEY) || 'null');
            if (Array.isArray(saved)) {
                return saved.filter(c => findLanguage(c));
            }
        } catch (e) {}

        const legacy = localStorage.getItem('subdl_preferred_lang');
        if (legacy) {
            if (legacy === 'all') return [];
            if (findLanguage(legacy)) return [findLanguage(legacy).code];
        }

        try {
            const user = window.ApiClient && await window.ApiClient.getCurrentUser();
            const pref = findLanguage(user?.Configuration?.SubtitleLanguagePreference);
            if (pref) {
                return pref.code === 'en' ? ['en'] : [pref.code, 'en'];
            }
        } catch (e) {}

        const serverDefaults = serverDefaultLanguages.filter(c => findLanguage(c));
        if (serverDefaults.length > 0) {
            return serverDefaults;
        }

        return ['en'];
    }

    function saveLanguages() {
        try {
            localStorage.setItem(LANG_STORAGE_KEY, JSON.stringify(selectedLanguages));
        } catch (e) {}
    }

    function languageButtonLabel() {
        if (!selectedLanguages || selectedLanguages.length === 0) return t('allLanguages');
        return selectedLanguages
            .map(c => (findLanguage(c)?.name || c).split(' / ').pop())
            .join(', ');
    }

    let currentItemData = null;
    let cachedSearchResults = [];

    // =========================================================
    // Jellyfin Web & PlaybackManager Integration
    // =========================================================
    function getPlaybackManager() {
        if (window.playbackManager) {
            return window.playbackManager;
        }

        if (window.webpackChunk) {
            try {
                window.webpackChunk.push([
                    ['subdl_probe_' + Math.random().toString(36).substring(7)],
                    {},
                    function (req) {
                        if (req && req.c) {
                            for (const id in req.c) {
                                const exp = req.c[id]?.exports;
                                if (!exp) continue;
                                if (exp.f && typeof exp.f.subtitleTracks === 'function' && typeof exp.f.getCurrentPlayer === 'function') {
                                    window.playbackManager = exp.f;
                                    break;
                                }
                                if (exp.default && typeof exp.default.subtitleTracks === 'function' && typeof exp.default.getCurrentPlayer === 'function') {
                                    window.playbackManager = exp.default;
                                    break;
                                }
                                if (typeof exp.subtitleTracks === 'function' && typeof exp.getCurrentPlayer === 'function') {
                                    window.playbackManager = exp;
                                    break;
                                }
                            }
                        }
                        if (!window.playbackManager && typeof req === 'function') {
                            try {
                                const m = req(68221);
                                if (m?.f && typeof m.f.subtitleTracks === 'function') {
                                    window.playbackManager = m.f;
                                }
                            } catch (e) {}
                        }
                    }
                ]);
            } catch (e) {
                console.warn('[SubtitleDownloader] Could not resolve playbackManager from webpack:', e);
            }
        }

        return window.playbackManager || null;
    }

    function getActivePlayer() {
        const pm = getPlaybackManager();
        if (pm && typeof pm.getCurrentPlayer === 'function') {
            const p = pm.getCurrentPlayer();
            if (p) return p;
        }
        return window.activeJellyfinPlayer || null;
    }

    function getActiveMediaSource() {
        const pm = getPlaybackManager();
        const player = getActivePlayer();
        if (pm && player && typeof pm.currentMediaSource === 'function') {
            try {
                const ms = pm.currentMediaSource(player);
                if (ms) return ms;
            } catch (e) {}
        }
        if (player?._currentPlayOptions?.mediaSource) {
            return player._currentPlayOptions.mediaSource;
        }
        return null;
    }

    // Check and handle auto-selection / auto-resume after reload or playback changes
    function checkPendingSubtitleSelection() {
        const pendingRaw = sessionStorage.getItem('subdl_pending_selection');
        if (!pendingRaw) return;

        let pending;
        try {
            pending = JSON.parse(pendingRaw);
        } catch (e) {
            sessionStorage.removeItem('subdl_pending_selection');
            return;
        }

        // Expire after 60 seconds
        if (Date.now() - pending.timestamp > 60000) {
            sessionStorage.removeItem('subdl_pending_selection');
            return;
        }

        const pm = getPlaybackManager();
        const player = getActivePlayer();

        // If player is NOT currently active (e.g. user reloaded and landed on home page):
        // Resume playing the exact item from the exact same moment
        if (!player && pm && typeof pm.play === 'function') {
            const serverId = pending.serverId || (window.ApiClient ? window.ApiClient.serverId() : '');
            console.log('[SubtitleDownloader] Auto-resuming video after reload from same moment:', pending.itemId, pending.startPositionTicks);

            sessionStorage.removeItem('subdl_pending_selection');

            const playOptions = {
                ids: [pending.itemId],
                serverId: serverId,
                startPositionTicks: pending.startPositionTicks || 0,
                fullscreen: true
            };
            if (pending.item) {
                playOptions.items = [pending.item];
            }
            if (pending.streamIndex != null && pending.streamIndex >= 0) {
                playOptions.subtitleStreamIndex = pending.streamIndex;
            }

            pm.play(playOptions).then(() => {
                console.log('[SubtitleDownloader] Resume playback initiated successfully.');
            }).catch(err => {
                console.error('[SubtitleDownloader] Error resuming playback:', err);
            });
            return;
        }

        // If player is active, search for the newly added subtitle track and select it
        if (player && pm) {
            const mediaSource = getActiveMediaSource();
            const streams = (mediaSource && Array.isArray(mediaSource.MediaStreams))
                ? mediaSource.MediaStreams
                : (typeof pm.subtitleTracks === 'function' ? pm.subtitleTracks(player) : []);

            if (Array.isArray(streams) && streams.length > 0) {
                const targetLang = (pending.language || '').toLowerCase();
                const targetIndex = pending.streamIndex;

                // Find matching subtitle stream
                const match = (targetIndex != null && streams.find(s => s.Type === 'Subtitle' && s.Index === targetIndex)) ||
                    streams.find(s =>
                        s.Type === 'Subtitle' &&
                        ((s.Language && s.Language.toLowerCase().startsWith(targetLang)) ||
                         (s.LanguageCode && s.LanguageCode.toLowerCase().startsWith(targetLang))) &&
                        (s.IsExternal || (s.Path && s.Path.endsWith('.srt')))
                    ) ||
                    streams.find(s =>
                        s.Type === 'Subtitle' &&
                        ((s.Language && s.Language.toLowerCase().startsWith(targetLang)) ||
                         (s.LanguageCode && s.LanguageCode.toLowerCase().startsWith(targetLang)))
                    );

                if (match && typeof pm.setSubtitleStreamIndex === 'function') {
                    console.log('[SubtitleDownloader] Auto-selecting new subtitle stream index:', match.Index, match.DisplayTitle);
                    pm.setSubtitleStreamIndex(match.Index, player);
                    sessionStorage.removeItem('subdl_pending_selection');
                    showToast(t('subtitleOn', { name: match.DisplayTitle || match.Language || pending.language }));
                }
            }
        }
    }

    // Observe player buttons bar
    // =========================================================
    // Buttons on the movie, season and episode detail pages
    // =========================================================
    let detailLookupId = null;
    let detailCache = { id: null, item: null };

    function detailItemId() {
        const hash = location.hash || '';
        const onDetails = /details/i.test(hash) || /details/i.test(location.pathname);
        if (!onDetails) return null;
        const query = hash.includes('?') ? hash.slice(hash.indexOf('?') + 1) : location.search.slice(1);
        return new URLSearchParams(query).get('id');
    }

    // Jellyfin keeps earlier pages (e.g. the series page) in the DOM; use the one that is actually shown
    function visibleDetailButtons() {
        const pages = Array.from(document.querySelectorAll('.itemDetailPage:not(.hide)'))
            .filter(p => p.getClientRects().length > 0 && getComputedStyle(p).visibility !== 'hidden');
        const page = pages[pages.length - 1];
        return page ? page.querySelector('.mainDetailButtons') : null;
    }

    async function attachDetailButton() {
        const id = detailItemId();
        const bar = visibleDetailButtons();
        if (!id || !bar || !window.ApiClient) return;

        const existing = bar.querySelector('.btnSubdlDetail');
        if (existing && existing.dataset.itemId === id) return;
        if (existing) existing.remove();
        if (detailLookupId === id) return;

        let item = detailCache.id === id ? detailCache.item : null;
        if (!item) {
            detailLookupId = id;
            try {
                item = await window.ApiClient.getItem(window.ApiClient.getCurrentUserId(), id);
                await loadLanguages();
            } catch (e) {
                item = null;
            } finally {
                detailLookupId = null;
            }
            detailCache = { id, item };
        }

        if (!item || !['Movie', 'Episode', 'Season'].includes(item.Type)) return;
        if (item.Type === 'Season' ? !canDownload : !canSearch) return;
        // The page may have moved on while we were asking the server: try again on the page shown now
        if (detailItemId() !== id) return;
        if (!bar.isConnected || visibleDetailButtons() !== bar) {
            setTimeout(attachDetailButton, 200);
            return;
        }

        if (bar.querySelector('.btnSubdlDetail')) return;

        const isSeason = item.Type === 'Season';
        const label = t(isSeason ? 'detailSeason' : 'detailEpisode');
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'button-flat detailButton emby-button btnSubdlDetail';
        btn.dataset.itemId = id;
        btn.title = label;
        btn.setAttribute('aria-label', label);
        btn.innerHTML = `<div class="detailButton-content"><span class="material-icons detailButton-icon" aria-hidden="true">${'closed_caption'}</span></div>`;
        btn.addEventListener('click', (e) => {
            e.preventDefault();
            e.stopPropagation();
            openSubtitleModal({ item, context: isSeason ? 'season' : 'episode' });
        });

        const more = bar.querySelector('.btnMoreCommands');
        if (more && more.parentNode === bar) {
            bar.insertBefore(btn, more);
        } else {
            bar.appendChild(btn);
        }
    }

    function initObserver() {
        if (window.Events) {
            window.Events.on(window, 'playerchange', checkPendingSubtitleSelection);
            window.Events.on(window, 'playbackstart', checkPendingSubtitleSelection);
        }

        const observer = new MutationObserver(() => {
            attachPlayerControls();
            attachDetailButton();
            checkPendingSubtitleSelection();
        });
        // Pages swap in after the URL changes; look again once the new page is shown
        window.addEventListener('hashchange', () => {
            attachDetailButton();
            setTimeout(attachDetailButton, 400);
            setTimeout(attachDetailButton, 1200);
        });
        observer.observe(document.body, { childList: true, subtree: true });

        attachPlayerControls();
        setTimeout(checkPendingSubtitleSelection, 300);
        setTimeout(checkPendingSubtitleSelection, 1000);
        setTimeout(checkPendingSubtitleSelection, 2500);
    }

    function getActiveButtonsBar() {
        return document.querySelector('[data-type="video-osd"]:not(.hide) .buttons') ||
               document.querySelector('.videoOsdBottom-maincontrols .buttons') ||
               document.querySelector('.osdControls .buttons');
    }

    function attachPlayerControls() {
        const bar = getActiveButtonsBar();
        if (!bar) return;
        // Asked once; the button is taken away again if this user may not search
        loadLanguages();
        if (!canSearch) return;

        // Download Subtitles Button
        if (!bar.querySelector('#btnSubtitleDownloader')) {
            const btn = document.createElement('button');
            btn.id = 'btnSubtitleDownloader';
            btn.type = 'button';
            btn.className = 'paper-icon-button-light autoSize btnDownloadSubtitles osdIconButton';
            btn.setAttribute('title', t('osdButton'));
            btn.setAttribute('aria-label', t('osdButton'));
            btn.innerHTML = `
                <span class="subdl-osd-icon">
                    <span class="material-icons" aria-hidden="true">closed_caption</span>
                    <span class="subdl-osd-badge material-icons" aria-hidden="true">arrow_downward</span>
                </span>
            `;

            btn.onclick = (e) => {
                e.stopPropagation();
                openSubtitleModal();
            };

            const subBtn = bar.querySelector('.btnSubtitles') || bar.querySelector('.btnAudio') || bar.querySelector('.btnVideoOsdSettings');
            if (subBtn && subBtn.parentNode === bar) {
                bar.insertBefore(btn, subBtn.nextSibling);
            } else {
                bar.appendChild(btn);
            }
        }
    }

    // =========================================================
    // Modal & In-Player Search UI
    // =========================================================
    async function getCurrentPlayingItem() {
        const pm = getPlaybackManager();
        const player = getActivePlayer();
        if (pm && player && typeof pm.currentItem === 'function') {
            try {
                const cur = pm.currentItem(player);
                if (cur && cur.Id) {
                    return cur;
                }
            } catch (e) {}
        }

        let itemId = document.querySelector('.btnUserRating')?.getAttribute('data-id');

        if (!itemId && window.ApiClient) {
            try {
                const sessions = await window.ApiClient.getSessions({ deviceId: window.ApiClient.deviceId() });
                if (sessions && sessions.length > 0 && sessions[0].NowPlayingItem) {
                    itemId = sessions[0].NowPlayingItem.Id;
                }
            } catch (ex) {
                console.warn('[SubtitleDownloader] Failed to fetch session item:', ex);
            }
        }

        if (!itemId) {
            const match = location.hash.match(/[?&]id=([a-f0-9]+)/i);
            if (match) itemId = match[1];
        }

        if (itemId && window.ApiClient) {
            try {
                return await window.ApiClient.getItem(window.ApiClient.getCurrentUserId(), itemId);
            } catch (ex) {
                console.warn('[SubtitleDownloader] Failed to get item details:', ex);
            }
        }

        return null;
    }

    // Where the modal was opened: 'player' (OSD button), 'episode' or 'season' (detail page buttons)
    let modalContext = 'player';

    async function openSubtitleModal(options = {}) {
        modalContext = options.context || 'player';
        await loadLanguages();
        if (selectedLanguages === null) {
            selectedLanguages = await resolveDefaultLanguages();
        }
        ensureModalDom();
        renderLanguageMenu();
        const backdrop = document.getElementById('subdlModalBackdrop');
        backdrop.classList.add('active');

        const titleEl = document.getElementById('subdlTitle');
        const metaEl = document.getElementById('subdlMeta');
        const inputEl = document.getElementById('subdlQueryInput');

        currentItemData = options.item || await getCurrentPlayingItem();
        document.querySelector('.subdl-modal')?.classList.toggle('season-only', modalContext === 'season');

        if (currentItemData) {
            let displayTitle = currentItemData.Name;
            let metaText = '';

            if (currentItemData.Type === 'Season') {
                displayTitle = currentItemData.SeriesName || currentItemData.Name;
                metaText = currentItemData.Name || '';
            } else if (currentItemData.SeriesName) {
                displayTitle = `${currentItemData.SeriesName} - S${String(currentItemData.ParentIndexNumber || 1).padStart(2, '0')}E${String(currentItemData.IndexNumber || 1).padStart(2, '0')}`;
                metaText = currentItemData.Name || '';
            } else if (currentItemData.ProductionYear) {
                metaText = String(currentItemData.ProductionYear);
            }

            titleEl.textContent = displayTitle;
            metaEl.textContent = metaText;
            inputEl.value = currentItemData.SeriesName || currentItemData.Name;
        } else {
            titleEl.textContent = t('activeVideo');
            metaEl.textContent = '';
            inputEl.value = '';
        }

        updateSeasonButton();
        exitSeasonView();

        try {
            inputEl.focus({ preventScroll: true });
        } catch (e) {}

        // Opened from a season page, or a season download is still running in the background
        if (modalContext === 'season' || (isEpisode() && savedSeasonJob())) {
            openSeasonView();
            return;
        }

        performSearch();
    }

    // =========================================================
    // Whole season: the server works through every episode in the background
    // =========================================================
    const SEASON_JOB_KEY = 'subdl_season_job';
    let seasonView = false;
    let seasonPollTimer = null;
    let seasonJob = null;

    function isEpisode() {
        return !!(currentItemData && currentItemData.Type !== 'Season' && (currentItemData.Type === 'Episode' || currentItemData.SeriesName));
    }

    function seasonNumberOf(item) {
        if (!item) return null;
        return item.Type === 'Season' ? item.IndexNumber : item.ParentIndexNumber;
    }

    function seasonKeyOf(item) {
        return item ? `${item.SeriesId || item.SeriesName}|${seasonNumberOf(item)}` : '';
    }

    function savedSeasonJob() {
        try {
            const saved = JSON.parse(sessionStorage.getItem(SEASON_JOB_KEY) || 'null');
            return saved && saved.season === seasonKeyOf(currentItemData) ? saved.id : null;
        } catch (e) {
            return null;
        }
    }

    function updateSeasonButton() {
        const btn = document.getElementById('subdlBtnSeason');
        if (btn) btn.hidden = !isEpisode() || !canDownload || modalContext === 'season';
    }

    function stopSeasonPolling() {
        clearTimeout(seasonPollTimer);
        seasonPollTimer = null;
    }

    function exitSeasonView() {
        seasonView = false;
        stopSeasonPolling();
        document.querySelector('.subdl-modal')?.classList.remove('in-season');
    }

    function enterSeasonView() {
        seasonView = true;
        document.querySelector('.subdl-modal')?.classList.add('in-season');
        setCount('');
    }

    async function openSeasonView() {
        if (!isEpisode() && currentItemData?.Type !== 'Season') return;
        closeLanguageMenu(false);
        enterSeasonView();
        const running = savedSeasonJob();
        if (running) {
            await pollSeason(running);
            return;
        }

        renderSeasonSetup();
    }

    function seasonLanguages() {
        const codes = (selectedLanguages && selectedLanguages.length > 0)
            ? selectedLanguages
            : SUPPORTED_LANGUAGES.map(l => l.code);
        return codes.map(c => ({ code: c, name: (findLanguage(c)?.name || c).split(' / ').pop() }));
    }

    function renderSeasonSetup() {
        const container = document.getElementById('subdlResults');
        const season = seasonNumberOf(currentItemData) ?? 1;
        const langs = seasonLanguages();
        const activeFilters = [filters.noSdh ? t('chipNoSdh') : null, filters.noForced ? t('chipNoForced') : null].filter(Boolean);
        container.innerHTML = `
            <div class="subdl-season">
                <div class="subdl-season-head">
                    <div class="subdl-state-icon"><span class="material-icons">playlist_add_check</span></div>
                    <div class="subdl-state-title">${escapeHtml(t('seasonTitle', { season }))}</div>
                    <div class="subdl-season-text">${escapeHtml(t('seasonIntro'))}</div>
                </div>
                <div class="subdl-season-form">
                    <span class="subdl-season-label">${escapeHtml(t('seasonLanguage'))}</span>
                    <div class="subdl-season-langs" role="radiogroup">
                        ${langs.map((l, i) => `
                            <button type="button" class="subdl-chip" role="radio" data-season-lang="${escapeHtml(l.code)}" aria-pressed="${i === 0}" aria-checked="${i === 0}">${escapeHtml(l.name)}</button>
                        `).join('')}
                    </div>
                </div>
                ${activeFilters.length ? `<div class="subdl-season-note">${escapeHtml(t('seasonFiltersNote', { filters: activeFilters.join(', ') }))}</div>` : ''}
                <div class="subdl-season-note">${escapeHtml(t('seasonQuotaNote'))}</div>
                <div class="subdl-season-actions">
                    <button type="button" class="subdl-chip" data-season-action="back">${escapeHtml(t(modalContext === 'season' ? 'closeAria' : 'back'))}</button>
                    <button type="button" class="subdl-search-btn" data-season-action="start">
                        <span class="material-icons">playlist_add_check</span><span>${escapeHtml(t('seasonStart'))}</span>
                    </button>
                </div>
            </div>`;
    }

    async function startSeason() {
        const chosen = document.querySelector('[data-season-lang][aria-pressed="true"]')?.getAttribute('data-season-lang');
        if (!chosen) return;
        try {
            const status = await window.ApiClient.ajax({
                type: 'POST',
                url: window.ApiClient.getUrl('SubtitleDownloader/SeasonDownload'),
                data: JSON.stringify({ ItemId: currentItemData.Id, Language: chosen, NoSdh: filters.noSdh, NoForced: filters.noForced }),
                contentType: 'application/json',
                dataType: 'json'
            });
            try {
                sessionStorage.setItem(SEASON_JOB_KEY, JSON.stringify({ id: status.Id, season: seasonKeyOf(currentItemData) }));
            } catch (e) {}
            renderSeasonStatus(status);
            scheduleSeasonPoll(status);
        } catch (ex) {
            showToast(t('seasonFailed'), await errorText(ex), true);
        }
    }

    async function pollSeason(jobId) {
        try {
            const status = await window.ApiClient.ajax({
                type: 'GET',
                url: window.ApiClient.getUrl(`SubtitleDownloader/SeasonDownload/${jobId}`),
                dataType: 'json'
            });
            if (!seasonView) return;
            renderSeasonStatus(status);
            scheduleSeasonPoll(status);
        } catch (e) {
            // The job is gone (server restarted or too old): start over
            try { sessionStorage.removeItem(SEASON_JOB_KEY); } catch (err) {}
            if (seasonView) renderSeasonSetup();
        }
    }

    function scheduleSeasonPoll(status) {
        stopSeasonPolling();
        if (status && status.State === 'Running' && seasonView && isModalOpen()) {
            seasonPollTimer = setTimeout(() => pollSeason(status.Id), 1500);
        }
    }

    const SEASON_ICONS = {
        Pending: 'schedule', Working: 'sync', Done: 'check_circle', Reused: 'download_done',
        Skipped: 'remove_circle_outline', NotFound: 'search_off', Failed: 'error_outline'
    };

    function seasonEpisodeText(e) {
        switch (e.State) {
            case 'Pending': return t('seasonWaiting');
            case 'Working': return t('seasonWorking');
            case 'Done': return [e.Provider, e.ReleaseName].filter(Boolean).join(' · ');
            case 'Reused': return t('seasonReused');
            case 'Skipped': return t('seasonHasSub');
            case 'NotFound': return t('seasonNotFound');
            default: return e.Message || t('downloadFailed');
        }
    }

    function renderSeasonStatus(status) {
        seasonJob = status;
        const container = document.getElementById('subdlResults');
        const eps = status.Episodes || [];
        const handled = eps.filter(e => e.State !== 'Pending' && e.State !== 'Working').length;
        const count = s => eps.filter(e => e.State === s).length;
        const running = status.State === 'Running';
        const pct = eps.length ? Math.round(handled / eps.length * 100) : 100;
        const summary = running
            ? t('seasonProgress', { n: handled, m: eps.length })
            : t('seasonSummary', {
                done: count('Done') + count('Reused'),
                skipped: count('Skipped'),
                failed: count('NotFound') + count('Failed')
            });

        container.innerHTML = `
            <div class="subdl-season">
                <div class="subdl-season-progress-head">
                    <div>
                        <div class="subdl-state-title">${escapeHtml(t('seasonTitle', { season: status.SeasonNumber ?? '' }))} · ${escapeHtml(status.LanguageName || status.Language)}</div>
                        <div class="subdl-season-text">${escapeHtml(running ? summary : `${t(status.State === 'Cancelled' ? 'seasonCancelled' : 'seasonDone')}: ${summary}`)}</div>
                    </div>
                    ${running
                        ? `<button type="button" class="subdl-chip" data-season-action="cancel">${escapeHtml(t('cancel'))}</button>`
                        : `<button type="button" class="subdl-chip" data-season-action="back">${escapeHtml(t(modalContext === 'season' ? 'closeAria' : 'backToResults'))}</button>`}
                </div>
                <div class="subdl-season-bar${running ? ' running' : ''}"><span style="width:${pct}%"></span></div>
                ${(status.Notes || []).map(n => `<div class="subdl-error-banner"><span class="material-icons">info</span><div>${escapeHtml(n)}</div></div>`).join('')}
                <ul class="subdl-season-list">
                    ${eps.map(e => `
                        <li class="subdl-season-ep state-${escapeHtml(e.State)}">
                            <span class="material-icons">${SEASON_ICONS[e.State] || 'help_outline'}</span>
                            <span class="subdl-season-ep-label">${escapeHtml(e.Label)}</span>
                            <span class="subdl-season-ep-text" title="${escapeHtml(seasonEpisodeText(e))}">${escapeHtml(seasonEpisodeText(e))}</span>
                        </li>`).join('')}
                </ul>
            </div>`;

        if (!running) {
            try { sessionStorage.removeItem(SEASON_JOB_KEY); } catch (e) {}
        }
    }

    async function onSeasonClick(e) {
        const lang = e.target.closest && e.target.closest('[data-season-lang]');
        if (lang) {
            e.stopPropagation();
            document.querySelectorAll('[data-season-lang]').forEach(b => {
                const on = b === lang;
                b.setAttribute('aria-pressed', String(on));
                b.setAttribute('aria-checked', String(on));
            });
            return;
        }

        const action = e.target.closest && e.target.closest('[data-season-action]');
        if (!action) return;
        e.stopPropagation();
        switch (action.getAttribute('data-season-action')) {
            case 'start':
                action.disabled = true;
                await startSeason();
                break;
            case 'cancel':
                action.disabled = true;
                try {
                    await window.ApiClient.ajax({
                        type: 'POST',
                        url: window.ApiClient.getUrl(`SubtitleDownloader/SeasonDownload/${seasonJob?.Id}/Cancel`)
                    });
                } catch (err) {}
                if (seasonJob) await pollSeason(seasonJob.Id);
                break;
            case 'back':
                if (modalContext === 'season') {
                    closeModal();
                    break;
                }

                exitSeasonView();
                if (cachedSearchResults && cachedSearchResults.length) {
                    renderResults(cachedSearchResults);
                } else {
                    performSearch();
                }
                break;
        }
    }

    async function errorText(ex) {
        let reason = ex?.message || String(ex);
        if (ex && typeof ex.text === 'function') {
            try {
                const text = await ex.text();
                try {
                    const body = JSON.parse(text);
                    reason = body?.Message || body?.message || body?.title || text;
                } catch (e) {
                    reason = text || `HTTP ${ex.status}`;
                }
            } catch (e) {}
        }
        return reason;
    }

    function closeModal() {
        closeLanguageMenu(false);
        stopSeasonPolling();
        const backdrop = document.getElementById('subdlModalBackdrop');
        if (backdrop) {
            backdrop.classList.remove('active');
        }
    }

    function isModalOpen() {
        const backdrop = document.getElementById('subdlModalBackdrop');
        return !!(backdrop && backdrop.classList.contains('active'));
    }

    // =========================================================
    // Language multi-select
    // =========================================================
    let languageMenuSnapshot = null;

    function renderLanguageMenu() {
        const btnLabel = document.getElementById('subdlLangBtnLabel');
        if (btnLabel) btnLabel.textContent = languageButtonLabel();

        const menu = document.getElementById('subdlLangMenu');
        if (!menu) return;

        const allChecked = selectedLanguages.length === 0;
        // Plain buttons, not <label>/<input>: other scripts on the player page can swallow
        // the browser's default checkbox click, buttons with our own handler always work
        const option = (code, name, checked, extraClass = '') => `
            <button type="button" class="subdl-lang-option${extraClass}" role="menuitemcheckbox" aria-checked="${checked}" data-code="${escapeHtml(code)}">
                <span class="subdl-check" aria-hidden="true"></span>
                <span>${escapeHtml(name)}</span>
            </button>`;
        menu.innerHTML = option('all', t('allLanguages'), allChecked, ' subdl-lang-all') +
            SUPPORTED_LANGUAGES.map(l => option(l.code, l.name, selectedLanguages.includes(l.code))).join('');
    }

    function onLanguageOptionClick(e) {
        e.stopPropagation();
        const btn = e.target.closest && e.target.closest('.subdl-lang-option');
        if (!btn) return;
        const code = btn.getAttribute('data-code');
        if (code === 'all') {
            selectedLanguages = [];
        } else if (selectedLanguages.includes(code)) {
            selectedLanguages = selectedLanguages.filter(c => c !== code);
        } else {
            selectedLanguages.push(code);
        }
        saveLanguages();
        renderLanguageMenu();
        // Keep keyboard focus on the same option after re-rendering
        focusLanguageOption(code);
    }

    function focusLanguageOption(code) {
        const el = document.querySelector(`#subdlLangMenu .subdl-lang-option[data-code="${CSS.escape(code)}"]`);
        if (el) el.focus({ preventScroll: true });
    }

    function isLanguageMenuOpen() {
        return !!document.getElementById('subdlLangMenu')?.classList.contains('open');
    }

    function openLanguageMenu() {
        const menu = document.getElementById('subdlLangMenu');
        if (!menu) return;
        languageMenuSnapshot = JSON.stringify(selectedLanguages);
        renderLanguageMenu();
        menu.classList.add('open');
        document.getElementById('subdlLangBtn')?.setAttribute('aria-expanded', 'true');
    }

    // Closing the menu searches again if the selection changed
    function closeLanguageMenu(searchIfChanged = true) {
        const menu = document.getElementById('subdlLangMenu');
        if (!menu || !menu.classList.contains('open')) return;
        menu.classList.remove('open');
        document.getElementById('subdlLangBtn')?.setAttribute('aria-expanded', 'false');
        const changed = languageMenuSnapshot !== JSON.stringify(selectedLanguages);
        languageMenuSnapshot = null;
        if (searchIfChanged && changed) performSearch();
    }

    // =========================================================
    // Keep keyboard and mouse wheel inside the modal
    // =========================================================
    // Jellyfin's player listens for keys (space = pause, arrows = seek, m = mute ...)
    // before the event reaches the modal, so stop it at the window capture phase
    // while the modal is open. Typing still works because preventDefault is not called.
    function onModalKey(e) {
        if (!isModalOpen()) return;

        e.stopImmediatePropagation();

        // Keys aimed at something behind the modal (e.g. a focused player button) do nothing
        const backdrop = document.getElementById('subdlModalBackdrop');
        if (backdrop && !(e.target instanceof Node && backdrop.contains(e.target)) && e.key !== 'Escape') {
            e.preventDefault();
        }

        if (e.type !== 'keydown') return;

        if (e.key === 'Escape') {
            e.preventDefault();
            if (isLanguageMenuOpen()) {
                closeLanguageMenu();
            } else {
                closeModal();
            }
        } else if (e.key === 'Enter' && e.target && e.target.id === 'subdlQueryInput') {
            e.preventDefault();
            performSearch();
        }
    }

    ['keydown', 'keypress', 'keyup'].forEach(type => window.addEventListener(type, onModalKey, true));

    function stateHtml(icon, title, text, isError) {
        return `
            <div class="subdl-empty-state">
                <div class="subdl-state-icon${isError ? ' is-error' : ''}"><span class="material-icons">${icon}</span></div>
                <div class="subdl-state-title">${escapeHtml(title)}</div>
                ${text ? `<div>${escapeHtml(text)}</div>` : ''}
            </div>
        `;
    }

    function setCount(text) {
        const el = document.getElementById('subdlCount');
        if (el) el.textContent = text || '';
    }

    function skeletonHtml() {
        const row = (w1, w2) => `
            <div class="subdl-skeleton" aria-hidden="true">
                <span class="sk sk-icon"></span>
                <div class="sk-lines"><span class="sk sk-line" style="width:${w1}%"></span><span class="sk sk-line" style="width:${w2}%"></span></div>
                <span class="sk sk-btn"></span>
            </div>`;
        return row(72, 44) + row(58, 36) + row(66, 40) + row(50, 30);
    }

    async function performSearch() {
        if (seasonView) exitSeasonView();
        if (!currentItemData) {
            document.getElementById('subdlResults').innerHTML = stateHtml('error_outline', t('nothingPlaying'), t('nothingPlayingText'), true);
            setCount('');
            return;
        }

        const resultsEl = document.getElementById('subdlResults');
        const queryEl = document.getElementById('subdlQueryInput');

        if (!canSearch) {
            resultsEl.innerHTML = stateHtml('lock', t('noSearchPermission'), t('noSearchPermissionText'), true);
            setCount('');
            return;
        }

        const itemId = currentItemData.Id;
        const savedLoaded = loadSavedSubtitles(itemId);

        const lang = (selectedLanguages && selectedLanguages.length > 0) ? selectedLanguages.join(',') : 'all';
        const query = queryEl.value.trim();

        resultsEl.innerHTML = skeletonHtml();
        setCount(t('searching'));

        try {
            const url = window.ApiClient.getUrl('SubtitleDownloader/Search', {
                itemId: currentItemData.Id,
                language: lang,
                query: query
            });

            const response = await window.ApiClient.ajax({
                type: 'GET',
                url: url,
                dataType: 'json'
            });

            await savedLoaded;
            // The window may show another video by now
            if (!currentItemData || currentItemData.Id !== itemId) return;
            cachedSearchResults = response.results || [];
            cachedSearchErrors = Array.isArray(response.errors) ? response.errors : [];
            renderResults(cachedSearchResults);
        } catch (ex) {
            resultsEl.innerHTML = stateHtml('cloud_off', t('searchFailed'), ex?.message || String(ex), true);
            setCount('');
        }
    }

    const compactNumber = (() => {
        try {
            const f = new Intl.NumberFormat(undefined, { notation: 'compact', maximumFractionDigits: 1 });
            return n => f.format(n);
        } catch (e) {
            return n => String(n);
        }
    })();

    // =========================================================
    // Subtitles already saved next to the video (by this plugin), with delete
    // =========================================================
    async function loadSavedSubtitles(itemId) {
        try {
            const list = await window.ApiClient.ajax({
                type: 'GET',
                url: window.ApiClient.getUrl('SubtitleDownloader/Downloaded', { itemId }),
                dataType: 'json'
            });
            if (currentItemData && currentItemData.Id === itemId) {
                savedSubtitles = Array.isArray(list) ? list : [];
            }
        } catch (e) {
            savedSubtitles = [];
        }
    }

    function savedSubtitlesHtml() {
        if (savedSubtitles.length === 0) return '';
        const rows = savedSubtitles.map(s => {
            const name = [s.LanguageName || s.Language, s.HearingImpaired ? 'SDH' : '', s.Forced ? t('forced') : ''].filter(Boolean).join(' · ');
            return `
                <li class="subdl-saved-item">
                    <span class="material-icons" aria-hidden="true">subtitles</span>
                    <span class="subdl-saved-name" title="${escapeHtml(s.FileName)}">${escapeHtml(name)}</span>
                    <span class="subdl-saved-provider">${escapeHtml(s.Provider || '')}</span>
                    ${canDelete ? `<button type="button" class="subdl-chip subdl-saved-delete" data-delete-file="${escapeHtml(s.FileName)}" title="${escapeHtml(t('deleteTip', { name: s.FileName }))}">
                        <span class="material-icons" aria-hidden="true">delete_outline</span><span>${escapeHtml(t('deleteSub'))}</span>
                    </button>` : ''}
                </li>`;
        }).join('');
        return `
            <div class="subdl-saved" title="${escapeHtml(t('savedTip'))}">
                <div class="subdl-saved-title">${escapeHtml(t('savedTitle'))}</div>
                <ul class="subdl-saved-list">${rows}</ul>
            </div>`;
    }

    // First click asks, second click deletes
    async function onSavedClick(e) {
        const btn = e.target.closest && e.target.closest('[data-delete-file]');
        if (!btn || !currentItemData) return;
        e.stopPropagation();
        if (btn.dataset.confirm !== '1') {
            btn.dataset.confirm = '1';
            btn.classList.add('is-confirm');
            btn.lastElementChild.textContent = t('confirmDelete');
            setTimeout(() => {
                if (btn.isConnected) {
                    btn.dataset.confirm = '';
                    btn.classList.remove('is-confirm');
                    btn.lastElementChild.textContent = t('deleteSub');
                }
            }, 4000);
            return;
        }

        const fileName = btn.getAttribute('data-delete-file');
        const itemId = currentItemData.Id;
        btn.disabled = true;
        try {
            await window.ApiClient.ajax({
                type: 'DELETE',
                url: window.ApiClient.getUrl('SubtitleDownloader/Downloaded', { itemId, fileName })
            });
            const gone = savedSubtitles.find(s => s.FileName === fileName);
            savedSubtitles = savedSubtitles.filter(s => s.FileName !== fileName);
            // The same subtitle in the list can be downloaded again
            (cachedSearchResults || []).forEach(r => {
                if (gone && r.HistoryKey && r.HistoryKey === gone.Key) r.AlreadyDownloaded = false;
            });
            showToast(t('subtitleDeleted'));
            if (!seasonView) renderResults(cachedSearchResults);
        } catch (ex) {
            btn.disabled = false;
            showToast(t('deleteFailed'), await errorText(ex), true);
        }
    }

    function renderResults(results) {
        const container = document.getElementById('subdlResults');
        results = results || [];

        const filtered = applyFilters(results);
        renderFilterChips(results);

        setCount(results.length === 0 ? '' :
            filtersActive() ? t('countFiltered', { n: filtered.length, m: results.length }) :
            t(results.length === 1 ? 'count1' : 'countN', { n: results.length }));

        // Provider problems (bad API key, rate limit, quota ...) are shown instead of a silent empty list
        const errorBanner = cachedSearchErrors.length > 0 ? `
            <div class="subdl-error-banner">
                <span class="material-icons">error_outline</span>
                <div>${cachedSearchErrors.map(e => `<div>${escapeHtml(e)}</div>`).join('')}</div>
            </div>
        ` : '';

        if (filtered.length === 0) {
            container.innerHTML = errorBanner + savedSubtitlesHtml() + (results.length > 0
                ? stateHtml('filter_alt_off', t('noFilterMatch'), t('noFilterMatchText')) +
                    `<div class="subdl-state-action"><button type="button" class="subdl-chip" data-filter="clear">${escapeHtml(t('clearFilters'))}</button></div>`
                : stateHtml('subtitles_off', t('noSubs'), t('noSubsText')));
            return;
        }

        container.innerHTML = errorBanner + (canDownload ? '' : `
            <div class="subdl-error-banner is-info">
                <span class="material-icons">lock</span>
                <div>${escapeHtml(t('noPermission'))}</div>
            </div>
        `) + savedSubtitlesHtml();

        filtered.forEach((item, index) => {
            const card = document.createElement('div');
            card.className = `subdl-result-card${item.IsHashMatch ? ' is-hash-match' : ''}${item.IsReleaseMatch ? ' is-release-match' : ''}`;
            card.style.animationDelay = `${Math.min(index, 12) * 25}ms`;

            const provider = String(item.Provider || '');
            let providerClass = 'provider-os';
            if (provider.toLowerCase().includes('subdl')) providerClass = 'provider-subdl';
            else if (provider.toLowerCase().includes('jellyfin')) providerClass = 'provider-jf';

            const matchIcon = item.IsHashMatch ? 'verified' : item.IsReleaseMatch ? 'movie_filter' : item.IsSourceMatch ? 'album' : 'subtitles';
            const matchPill = item.IsHashMatch
                ? `<span class="subdl-match-pill hash" title="${escapeHtml(t('perfectSyncTip'))}">${escapeHtml(t('perfectSync'))}</span>`
                : item.IsReleaseMatch ? `<span class="subdl-match-pill release" title="${escapeHtml(t('releaseMatchTip'))}">${escapeHtml(t('releaseMatch'))}</span>`
                : item.IsSourceMatch ? `<span class="subdl-match-pill source" title="${escapeHtml(t('sameSourceTip'))}">${escapeHtml(t('sameSource'))}</span>` : '';

            const meta = [
                `<span class="subdl-meta-item ${providerClass}"><span class="subdl-provider-dot"></span>${escapeHtml(provider)}</span>`,
                `<span class="subdl-meta-item">${escapeHtml(item.LanguageName || item.Language)}</span>`,
                item.DownloadCount ? `<span class="subdl-meta-item"><span class="material-icons">download</span>${compactNumber(item.DownloadCount)}</span>` : '',
                item.Rating ? `<span class="subdl-meta-item"><span class="material-icons">star</span>${Number(item.Rating).toFixed(1)}</span>` : ''
            ].join('');
            const flags = (item.HearingImpaired ? `<span class="subdl-tag" title="${escapeHtml(t('sdhTip'))}">SDH</span>` : '') +
                (item.Forced ? `<span class="subdl-tag" title="${escapeHtml(t('forcedTip'))}">${escapeHtml(t('forced'))}</span>` : '');

            card.innerHTML = `
                <div class="subdl-match-icon"><span class="material-icons">${matchIcon}</span></div>
                <div class="subdl-result-info">
                    <div class="subdl-release-row">
                        <div class="subdl-release-name" title="${escapeHtml(item.ReleaseName)}">${escapeHtml(item.ReleaseName)}</div>
                        ${matchPill}
                        ${item.IsSeasonPack ? `<span class="subdl-match-pill pack" title="${escapeHtml(t('seasonPackTip'))}">${escapeHtml(t('seasonPack'))}</span>` : ''}
                        ${item.AlreadyDownloaded ? `<span class="subdl-match-pill downloaded" title="${escapeHtml(t('downloadedTip'))}"><span class="material-icons">download_done</span>${escapeHtml(t('downloaded'))}</span>` : ''}
                    </div>
                    <div class="subdl-badges-row">${meta}${flags}</div>
                </div>
                <button type="button" class="subdl-download-btn${item.AlreadyDownloaded ? ' reuse' : (index === 0 && (item.IsHashMatch || item.IsReleaseMatch) ? ' primary' : '')}" id="btnDl_${index}"${item.AlreadyDownloaded ? ` title="${escapeHtml(t('downloadedTip'))}"` : ''}>
                    <span class="material-icons">${item.AlreadyDownloaded ? 'subtitles' : 'download'}</span>
                    <span>${escapeHtml(t(item.AlreadyDownloaded ? 'use' : 'download'))}</span>
                </button>
            `;

            const dlBtn = card.querySelector(`#btnDl_${index}`);
            if (canDownload) {
                dlBtn.onclick = () => downloadAndApplySubtitle(item, dlBtn);
            } else {
                dlBtn.remove();
            }

            container.appendChild(card);
        });
    }

    async function downloadAndApplySubtitle(item, btnElement) {
        btnElement.disabled = true;
        btnElement.innerHTML = `
            <div class="subdl-spinner"></div>
            <span>${escapeHtml(t('downloading'))}</span>
        `;

        try {
            const downloadUrl = window.ApiClient.getUrl('SubtitleDownloader/Download');
            const payload = {
                ItemId: currentItemData.Id,
                SubtitleId: item.Id,
                Provider: item.Provider,
                Language: item.Language || 'en',
                DownloadUrl: item.DownloadUrl,
                FileId: item.FileId,
                Forced: !!item.Forced,
                HearingImpaired: !!item.HearingImpaired
            };

            const response = await window.ApiClient.ajax({
                type: 'POST',
                url: downloadUrl,
                data: JSON.stringify(payload),
                contentType: 'application/json',
                dataType: 'json'
            });

            if (!response.Success) {
                throw new Error(response.Message || 'Download failed');
            }

            // Remember it, so a new render of this list shows it as downloaded
            item.AlreadyDownloaded = true;
            loadSavedSubtitles(currentItemData.Id).then(() => {
                if (isModalOpen() && !seasonView) renderResults(cachedSearchResults);
            });
            btnElement.className = 'subdl-download-btn applied';
            btnElement.innerHTML = `
                <span class="material-icons">check</span>
                <span>${escapeHtml(t('applied'))}</span>
            `;

            // From a detail page: nothing is playing, so just confirm (never start playback)
            if (modalContext !== 'player') {
                if (response.AlreadyDownloaded) {
                    showToast(t('usingExisting'));
                } else {
                    showToast(t('subtitleDownloaded'), response.QuotaInfo);
                }
                return;
            }

            // Capture current playback tick position and item details
            const video = document.querySelector('video') || document.querySelector('.htmlvideoplayer');
            const currentTicks = (video && video.currentTime)
                ? Math.floor(video.currentTime * 10000000)
                : 0;

            const pm = getPlaybackManager();
            const player = getActivePlayer();
            const serverId = currentItemData.ServerId || (window.ApiClient ? window.ApiClient.serverId() : '');

            // Store in sessionStorage with full details in case user reloads the browser
            try {
                sessionStorage.setItem('subdl_pending_selection', JSON.stringify({
                    itemId: currentItemData.Id,
                    item: currentItemData,
                    serverId: serverId,
                    startPositionTicks: currentTicks,
                    streamIndex: response.StreamIndex,
                    language: item.Language || response.Language || 'en',
                    languageName: item.LanguageName || item.Language,
                    timestamp: Date.now()
                }));
            } catch (storageErr) {
                console.warn('[SubtitleDownloader] sessionStorage error:', storageErr);
            }

            closeModal();
            if (response.AlreadyDownloaded) {
                showToast(t('usingExisting'));
            } else {
                showToast(t('subtitleDownloaded'), response.QuotaInfo);
            }

            // Fetch fresh item metadata from server so updated media streams are known
            let targetItem = currentItemData;
            if (window.ApiClient && currentItemData?.Id) {
                try {
                    targetItem = await window.ApiClient.getItem(window.ApiClient.getCurrentUserId(), currentItemData.Id) || currentItemData;
                } catch (e) {}
            }

            // Resume playback of the exact video from the exact same moment without reloading page
            if (pm && typeof pm.play === 'function') {
                console.log('[SubtitleDownloader] In-player resume from moment:', currentTicks, 'with subtitle index:', response.StreamIndex);

                const playOptions = {
                    items: [targetItem],
                    ids: [targetItem.Id],
                    serverId: serverId,
                    startPositionTicks: currentTicks,
                    fullscreen: true
                };

                if (response.StreamIndex != null && response.StreamIndex >= 0) {
                    playOptions.subtitleStreamIndex = response.StreamIndex;
                }

                pm.play(playOptions).then(() => {
                    console.log('[SubtitleDownloader] Play resumed successfully at moment:', currentTicks);
                    // Ensure the downloaded subtitle stream is selected
                    if (response.StreamIndex != null && response.StreamIndex >= 0) {
                        setTimeout(() => {
                            const curPlayer = getActivePlayer();
                            if (curPlayer && typeof pm.setSubtitleStreamIndex === 'function') {
                                pm.setSubtitleStreamIndex(response.StreamIndex, curPlayer);
                            }
                        }, 600);
                    }
                }).catch(err => {
                    console.warn('[SubtitleDownloader] In-player resume error:', err);
                });
            }

        } catch (ex) {
            btnElement.disabled = false;
            btnElement.className = 'subdl-download-btn';
            btnElement.innerHTML = `
                <span class="material-icons">refresh</span>
                <span>${escapeHtml(t('retry'))}</span>
            `;
            let reason = ex?.message || String(ex);
            // ApiClient rejects with the fetch Response; the server puts the reason in the body
            if (ex && typeof ex.text === 'function') {
                try {
                    const text = await ex.text();
                    try {
                        const body = JSON.parse(text);
                        reason = body?.Message || body?.message || text;
                    } catch (e) {
                        reason = text || `HTTP ${ex.status}`;
                    }
                } catch (e) {}
            }
            showToast(t('downloadFailed'), reason, true);
        }
    }

    let toastTimer = null;

    function showToast(message, detail, isError) {
        let toast = document.getElementById('subdlToast');
        if (!toast) {
            toast = document.createElement('div');
            toast.id = 'subdlToast';
            toast.className = 'subdl-toast';
            document.body.appendChild(toast);
        }

        toast.innerHTML = `<span class="subdl-toast-icon"><span class="material-icons">${isError ? 'error_outline' : 'check'}</span></span><span class="subdl-toast-text"><span>${escapeHtml(message)}</span>${detail ? `<span class="subdl-toast-detail">${escapeHtml(detail)}</span>` : ''}</span>`;
        toast.classList.toggle('is-error', !!isError);
        toast.setAttribute('role', isError ? 'alert' : 'status');
        toast.classList.add('show');

        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => {
            toast.classList.remove('show');
        }, isError ? 7000 : 3500);
    }

    function ensureModalDom() {
        if (document.getElementById('subdlModalBackdrop')) {
            return;
        }

        const backdrop = document.createElement('div');
        backdrop.id = 'subdlModalBackdrop';
        backdrop.className = 'subdl-modal-backdrop';

        backdrop.innerHTML = `
            <div class="subdl-modal" role="dialog" aria-modal="true" aria-labelledby="subdlTitle" onclick="event.stopPropagation();">
                <div class="subdl-modal-header">
                    <div class="subdl-title-box">
                        <div class="subdl-title-icon"><span class="material-icons">subtitles</span></div>
                        <div class="subdl-title-text">
                            <h3 id="subdlTitle">${escapeHtml(t('title'))}</h3>
                            <div id="subdlMeta" class="subdl-subtitle-meta"></div>
                        </div>
                    </div>
                    <div class="subdl-header-actions">
                        <button type="button" class="subdl-chip subdl-season-btn" id="subdlBtnSeason" hidden title="${escapeHtml(t('wholeSeasonTip'))}">
                            <span class="material-icons">playlist_add_check</span><span>${escapeHtml(t('wholeSeason'))}</span>
                        </button>
                    <button type="button" class="subdl-close-btn" id="subdlBtnClose" title="${escapeHtml(t('close'))}" aria-label="${escapeHtml(t('closeAria'))}">
                        <span class="material-icons">close</span>
                    </button>
                    </div>
                </div>

                <div class="subdl-search-bar">
                    <div class="subdl-search-row">
                        <div class="subdl-search-field">
                            <span class="material-icons">search</span>
                            <input type="text" id="subdlQueryInput" class="subdl-search-input" placeholder="${escapeHtml(t('searchPlaceholder'))}" autocomplete="off" spellcheck="false" />
                        </div>
                        <div class="subdl-lang-picker">
                            <button type="button" id="subdlLangBtn" class="subdl-select-lang" title="${escapeHtml(t('subtitleLanguages'))}" aria-haspopup="true" aria-expanded="false">
                                <span class="material-icons">translate</span>
                                <span id="subdlLangBtnLabel"></span>
                                <span class="material-icons">expand_more</span>
                            </button>
                            <div id="subdlLangMenu" class="subdl-lang-menu"></div>
                        </div>
                        <button type="button" id="subdlBtnSearch" class="subdl-search-btn">
                            <span>${escapeHtml(t('search'))}</span>
                        </button>
                    </div>
                    <div class="subdl-filter-row">
                        <span id="subdlCount" class="subdl-count" aria-live="polite"></span>
                        <div id="subdlChips" class="subdl-chips" role="group"></div>
                    </div>
                </div>

                <div id="subdlResults" class="subdl-results-container"></div>
            </div>
        `;

        backdrop.onclick = closeModal;
        backdrop.querySelector('#subdlBtnClose').onclick = closeModal;
        backdrop.querySelector('#subdlBtnSeason').onclick = (e) => {
            e.stopPropagation();
            openSeasonView();
        };
        backdrop.querySelector('#subdlResults').addEventListener('click', onSeasonClick);
        backdrop.querySelector('#subdlResults').addEventListener('click', onSavedClick);

        backdrop.querySelector('#subdlBtnSearch').onclick = performSearch;

        backdrop.querySelector('#subdlLangBtn').onclick = (e) => {
            e.stopPropagation();
            if (isLanguageMenuOpen()) {
                closeLanguageMenu();
            } else {
                openLanguageMenu();
            }
        };
        backdrop.querySelector('#subdlLangMenu').onclick = onLanguageOptionClick;
        // Clicking anywhere else in the modal closes the language menu
        backdrop.querySelector('.subdl-modal').addEventListener('click', () => closeLanguageMenu());

        // Scrolling the results must not change the player volume
        backdrop.addEventListener('wheel', (e) => e.stopPropagation(), { passive: true });
        backdrop.querySelector('#subdlChips').addEventListener('click', onChipClick);
        backdrop.querySelector('#subdlResults').addEventListener('click', onChipClick);

        document.body.appendChild(backdrop);
    }

    function escapeHtml(str) {
        if (!str) return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    // Initialize
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initObserver);
    } else {
        initObserver();
    }
})();
