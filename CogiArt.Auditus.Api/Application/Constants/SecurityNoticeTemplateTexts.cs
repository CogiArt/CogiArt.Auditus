// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using CogiArt.Auditus.Api.Application.OwnerNotifications;
using CogiArt.Auditus.Api.Domain.Constants;
using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Auditus.Api.Application.Constants;

/// <summary>
/// The texts of the library's security notices in the four languages of the owner notifications. The name stands in quotation marks,
/// because another app or service chose it.
/// </summary>
public static class SecurityNoticeTemplateTexts
{
    /// <summary>The kinds Auditus can be told. The library has more: a kind only the house raises has no text here.</summary>
    public static IEnumerable<OwnerSecurityNoticeKind> Kinds => ByLanguage[OwnerNotificationLanguages.Default].Keys;

    public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<OwnerSecurityNoticeKind, SecurityNoticeTemplate>> ByLanguage =
        new Dictionary<string, IReadOnlyDictionary<OwnerSecurityNoticeKind, SecurityNoticeTemplate>>
        {
            [OwnerNotificationLanguages.De] = new Dictionary<OwnerSecurityNoticeKind, SecurityNoticeTemplate>
            {
                [OwnerSecurityNoticeKind.AppConnected] = new(
                    "Mit Auditus wurde eine App verbunden, die sich «{0}» nennt (der Name ist nicht geprüft): {1}.",
                    "Nicht du? Trenne die App in den Einstellungen, Bereich «KI», Karte «Verbundene Apps», ersetze die Schlüssel bei deinen Anbietern und ändere das Passwort."),
                [OwnerSecurityNoticeKind.ConnectedToHouse] = new(
                    "Auditus wurde auf dem Server mit «{0}» verbunden: {1}.",
                    "Nicht du? Dann hat jemand Zugriff auf deinen Server. Prüfe den Server und trenne die Verbindung."),
                [OwnerSecurityNoticeKind.AiAddressChanged] = new(
                    "Der KI-Anbieter «{0}» hat über die gemeinsamen Einstellungen eine neue Adresse bekommen: {1}.",
                    "Auditus schickt seine Anfragen ab jetzt dorthin. Nicht du? Prüfe die Adresse in den gemeinsamen Einstellungen."),
                [OwnerSecurityNoticeKind.HouseCredentialsChanged] = new(
                    "Bei «{0}» wurden das Passwort, die Authenticator-App oder die Wiederherstellungscodes geändert, oder jemand hat sich dort überall abgemeldet: {1}.",
                    "Was davon, weiss Auditus nicht. Nicht du? Prüfe dort die angemeldeten Geräte und ändere dort das Passwort."),
                [OwnerSecurityNoticeKind.HouseUnreachable] = new(
                    "«{0}» antwortet Auditus seit etwa einer Stunde nicht mehr. Stand: {1}.",
                    "Prüfe, ob die gemeinsame Anmeldung läuft. Auditus meldet sich, sobald sie wieder antwortet."),
                [OwnerSecurityNoticeKind.HouseReachableAgain] = new(
                    "«{0}» antwortet Auditus wieder wie gewohnt: {1}.",
                    "Du musst nichts tun."),
                [OwnerSecurityNoticeKind.HouseLinkEnded] = new(
                    "Die Verbindung zwischen Auditus und «{0}» wurde dort beendet, nicht in Auditus: {1}.",
                    "Nicht du? Prüfe dort die angemeldeten Geräte und ändere dort das Passwort."),
                [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = new(
                    "«{0}» antwortet, sagt Auditus aber seit etwa einer Stunde nicht mehr, ob sich deine Anmeldedaten dort geändert haben. Stand: {1}.",
                    "Prüfe dort, ob jemand etwas geändert hat, und ob die gemeinsame Anmeldung auf dem neuesten Stand ist."),
                [OwnerSecurityNoticeKind.PasskeyAdded] = new(
                    "Ein Passkey namens «{0}» wurde hinzugefügt: {1}.",
                    "Nicht du? Entferne ihn bei den Passkeys, ändere dein Passwort und melde dich überall ab."),
                [OwnerSecurityNoticeKind.PasskeyRemoved] = new(
                    "Der Passkey «{0}» wurde entfernt: {1}.",
                    "Nicht du? Prüfe die Passkeys, ändere dein Passwort und melde dich überall ab."),
            }.ToFrozenDictionary(),
            [OwnerNotificationLanguages.En] = new Dictionary<OwnerSecurityNoticeKind, SecurityNoticeTemplate>
            {
                [OwnerSecurityNoticeKind.AppConnected] = new(
                    "An app that calls itself \"{0}\" was connected to Auditus (the name is not verified): {1}.",
                    "Not you? Disconnect the app in the settings, section \"AI\", card \"Connected apps\", replace the keys at your providers and change the password."),
                [OwnerSecurityNoticeKind.ConnectedToHouse] = new(
                    "Auditus was connected to \"{0}\" on the server: {1}.",
                    "Not you? Then somebody has access to your server. Check the server and end the connection."),
                [OwnerSecurityNoticeKind.AiAddressChanged] = new(
                    "The AI provider \"{0}\" was given a new address through the shared settings: {1}.",
                    "From now on Auditus sends its requests there. Not you? Check the address in the shared settings."),
                [OwnerSecurityNoticeKind.HouseCredentialsChanged] = new(
                    "At \"{0}\" the password, the authenticator app or the recovery codes were changed, or somebody signed out everywhere: {1}.",
                    "Auditus does not know which. Not you? Check the signed-in devices there and change the password there."),
                [OwnerSecurityNoticeKind.HouseUnreachable] = new(
                    "\"{0}\" has not answered Auditus for about an hour. As of: {1}.",
                    "Check whether the shared sign-in is running. Auditus tells you as soon as it answers again."),
                [OwnerSecurityNoticeKind.HouseReachableAgain] = new(
                    "\"{0}\" answers Auditus as usual again: {1}.",
                    "There is nothing you need to do."),
                [OwnerSecurityNoticeKind.HouseLinkEnded] = new(
                    "The connection between Auditus and \"{0}\" was ended there, not in Auditus: {1}.",
                    "Not you? Check the signed-in devices there and change the password there."),
                [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = new(
                    "\"{0}\" answers, but for about an hour it has no longer told Auditus whether your sign-in details there have changed. As of: {1}.",
                    "Check there whether somebody changed something, and whether the shared sign-in is up to date."),
                [OwnerSecurityNoticeKind.PasskeyAdded] = new(
                    "A passkey named \"{0}\" was added: {1}.",
                    "Not you? Remove it under passkeys, change your password and sign out everywhere."),
                [OwnerSecurityNoticeKind.PasskeyRemoved] = new(
                    "The passkey \"{0}\" was removed: {1}.",
                    "Not you? Check the passkeys, change your password and sign out everywhere."),
            }.ToFrozenDictionary(),
            [OwnerNotificationLanguages.Fr] = new Dictionary<OwnerSecurityNoticeKind, SecurityNoticeTemplate>
            {
                [OwnerSecurityNoticeKind.AppConnected] = new(
                    "Une application qui se nomme « {0} » a été connectée à Auditus (le nom n'est pas vérifié) : {1}.",
                    "Ce n'est pas vous ? Déconnectez l'application dans les paramètres, section « IA », carte « Applications connectées », remplacez les clés chez vos fournisseurs et changez le mot de passe."),
                [OwnerSecurityNoticeKind.ConnectedToHouse] = new(
                    "Auditus a été connecté à « {0} » sur le serveur : {1}.",
                    "Ce n'est pas vous ? Alors quelqu'un a accès à votre serveur. Vérifiez le serveur et coupez la connexion."),
                [OwnerSecurityNoticeKind.AiAddressChanged] = new(
                    "Le fournisseur d'IA « {0} » a reçu une nouvelle adresse par les réglages communs : {1}.",
                    "Auditus y envoie désormais ses demandes. Ce n'est pas vous ? Vérifiez l'adresse dans les réglages communs."),
                [OwnerSecurityNoticeKind.HouseCredentialsChanged] = new(
                    "Chez « {0} », le mot de passe, l'application d'authentification ou les codes de récupération ont été modifiés, ou quelqu'un s'y est déconnecté partout : {1}.",
                    "Auditus ne sait pas ce qui a changé. Ce n'est pas vous ? Vérifiez-y les appareils connectés et changez-y le mot de passe."),
                [OwnerSecurityNoticeKind.HouseUnreachable] = new(
                    "« {0} » ne répond plus à Auditus depuis environ une heure. État : {1}.",
                    "Vérifiez que la connexion commune fonctionne. Auditus vous prévient dès qu'elle répond de nouveau."),
                [OwnerSecurityNoticeKind.HouseReachableAgain] = new(
                    "« {0} » répond de nouveau normalement à Auditus : {1}.",
                    "Vous n'avez rien à faire."),
                [OwnerSecurityNoticeKind.HouseLinkEnded] = new(
                    "La connexion entre Auditus et « {0} » a été coupée là-bas, pas dans Auditus : {1}.",
                    "Ce n'est pas vous ? Vérifiez-y les appareils connectés et changez-y le mot de passe."),
                [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = new(
                    "« {0} » répond, mais n'indique plus à Auditus depuis environ une heure si vos données de connexion y ont changé. État : {1}.",
                    "Vérifiez-y si quelqu'un a modifié quelque chose et si la connexion commune est à jour."),
                [OwnerSecurityNoticeKind.PasskeyAdded] = new(
                    "Une clé d'accès nommée « {0} » a été ajoutée : {1}.",
                    "Ce n'est pas vous ? Supprimez-la dans les clés d'accès, changez votre mot de passe et déconnectez-vous partout."),
                [OwnerSecurityNoticeKind.PasskeyRemoved] = new(
                    "La clé d'accès « {0} » a été supprimée : {1}.",
                    "Ce n'est pas vous ? Vérifiez les clés d'accès, changez votre mot de passe et déconnectez-vous partout."),
            }.ToFrozenDictionary(),
            [OwnerNotificationLanguages.It] = new Dictionary<OwnerSecurityNoticeKind, SecurityNoticeTemplate>
            {
                [OwnerSecurityNoticeKind.AppConnected] = new(
                    "Un'app che si chiama «{0}» è stata collegata ad Auditus (il nome non è verificato): {1}.",
                    "Non sei tu? Scollega l'app nelle impostazioni, sezione «IA», scheda «App collegate», sostituisci le chiavi presso i tuoi fornitori e cambia la password."),
                [OwnerSecurityNoticeKind.ConnectedToHouse] = new(
                    "Auditus è stato collegato a «{0}» sul server: {1}.",
                    "Non sei tu? Allora qualcuno ha accesso al tuo server. Controlla il server e interrompi il collegamento."),
                [OwnerSecurityNoticeKind.AiAddressChanged] = new(
                    "Il fornitore di IA «{0}» ha ricevuto un nuovo indirizzo dalle impostazioni comuni: {1}.",
                    "Da ora Auditus invia lì le sue richieste. Non sei tu? Controlla l'indirizzo nelle impostazioni comuni."),
                [OwnerSecurityNoticeKind.HouseCredentialsChanged] = new(
                    "Presso «{0}» sono stati modificati la password, l'app di autenticazione o i codici di recupero, oppure qualcuno si è disconnesso ovunque: {1}.",
                    "Auditus non sa che cosa. Non sei tu? Controlla lì i dispositivi collegati e cambia lì la password."),
                [OwnerSecurityNoticeKind.HouseUnreachable] = new(
                    "«{0}» non risponde ad Auditus da circa un'ora. Stato: {1}.",
                    "Controlla che l'accesso comune sia in funzione. Auditus ti avvisa appena risponde di nuovo."),
                [OwnerSecurityNoticeKind.HouseReachableAgain] = new(
                    "«{0}» risponde di nuovo normalmente ad Auditus: {1}.",
                    "Non devi fare nulla."),
                [OwnerSecurityNoticeKind.HouseLinkEnded] = new(
                    "Il collegamento tra Auditus e «{0}» è stato interrotto lì, non in Auditus: {1}.",
                    "Non sei tu? Controlla lì i dispositivi collegati e cambia lì la password."),
                [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = new(
                    "«{0}» risponde, ma da circa un'ora non dice più ad Auditus se i tuoi dati di accesso lì sono cambiati. Stato: {1}.",
                    "Controlla lì se qualcuno ha modificato qualcosa e se l'accesso comune è aggiornato."),
                [OwnerSecurityNoticeKind.PasskeyAdded] = new(
                    "È stata aggiunta una passkey di nome «{0}»: {1}.",
                    "Non sei tu? Rimuovila tra le passkey, cambia la password e disconnettiti ovunque."),
                [OwnerSecurityNoticeKind.PasskeyRemoved] = new(
                    "La passkey «{0}» è stata rimossa: {1}.",
                    "Non sei tu? Controlla le passkey, cambia la password e disconnettiti ovunque."),
            }.ToFrozenDictionary(),
        }.ToFrozenDictionary();
}
