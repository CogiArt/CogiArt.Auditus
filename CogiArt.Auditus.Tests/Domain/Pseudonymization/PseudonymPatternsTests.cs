// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Auditus.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;
using static CogiArt.Auditus.Tests.Domain.Pseudonymization.PseudonymTestSupport;

namespace CogiArt.Auditus.Tests.Domain.Pseudonymization;

/// <summary>
/// The pattern rules without a dictionary: which values become tokens (mail, phone, url, IBAN, AHV, reference numbers, card numbers) and
/// which ordinary text stays as it is (dates, amounts, times, short numbers).
/// </summary>
[TestFixture]
public class PseudonymPatternsTests
{
    private const int LongTextChars = 100_000;
    private const int LongTextMilliseconds = 5_000;

    private const int PieceSeed = 20270101;
    private const int PieceRounds = 20000;
    private const int PiecesPerText = 6;

    [Test]
    public void Mail_phone_url_iban_ahv_and_reference_numbers_become_tokens()
    {
        const string text =
            "Write to anna@example.ch or call +41 44 123 45 67, see https://example.org/a?b=1 and www.example.com. " +
            "IBAN CH93 0076 2011 6238 5295 7, AHV 756.1234.5678.97, ref 123456789012.";

        Forward(text).ShouldBe(
            "Write to MAIL-0001 or call TEL-0001, see URL-0001 and URL-0002. IBAN IBAN-0001, AHV AHV-0001, ref REF-0001.");
    }

    [Test]
    public void Dates_amounts_times_and_short_numbers_stay()
    {
        const string text =
            "Deadline 2026-12-01 or 01.12.2026, CHF 1'250.50, at 12:30, invoice 4711, +5 % more, 01/12/2026 - 05/12/2026, id 20261201.";

        Forward(text).ShouldBe(text);
    }

    [Test]
    public void The_same_value_gets_the_same_token_and_each_kind_counts_by_itself()
    {
        Forward("a@x.ch b@x.ch a@x.ch 0791234567, 0791234568").ShouldBe("MAIL-0001 MAIL-0002 MAIL-0001 TEL-0001, TEL-0002");
    }

    [Test]
    public void A_mail_address_inside_a_url_is_part_of_the_url()
    {
        Forward("open https://example.org/unsub?e=anna@example.ch now").ShouldBe("open URL-0001 now");
    }

    [Test]
    public void An_iban_without_a_valid_checksum_is_not_taken_for_one()
    {
        Forward("CH00 0076 2011 6238 5295 7").ShouldNotContain("IBAN-");
    }

    [Test]
    public void An_iban_stops_before_the_next_word()
    {
        Forward("pay CH93 0076 2011 6238 5295 7 until Friday").ShouldBe("pay IBAN-0001 until Friday");
    }

    [Test]
    public void A_card_number_with_a_valid_luhn_sum_is_a_reference_and_one_without_is_not()
    {
        Forward("card 4111 1111 1111 1111 ok").ShouldBe("card REF-0001 ok");
        Forward("card 4111 1111 1111 1112 ok").ShouldBe("card 4111 1111 1111 1112 ok");
    }

    [Test]
    public void A_swiss_phone_with_a_slash_is_a_phone_and_a_date_range_is_not()
    {
        Forward("call 044/123 45 67 today").ShouldBe("call TEL-0001 today");
        Forward("from 01-12-2026 - 05-12-2026").ShouldBe("from 01-12-2026 - 05-12-2026");
    }

    [Test]
    public void A_phone_without_the_leading_zero_or_plus_and_with_less_than_nine_digits_stays()
    {
        Forward("room 12 34 56 78").ShouldBe("room 12 34 56 78");
        Forward("short 044 123 45").ShouldBe("short 044 123 45");
    }

    [Test]
    public void Trailing_punctuation_is_not_part_of_a_url()
    {
        Forward("see (https://example.org/x), and www.example.com/a!").ShouldBe("see (URL-0001), and URL-0002!");
    }

    [TestCase("Tel:079 123 45 67", "Tel:TEL-0001")]
    [TestCase("Mobile:+41 79 123 45 67", "Mobile:TEL-0001")]
    [TestCase("Tel.: 079 123 45 67 oder Fax:044 123 45 67", "Tel.: TEL-0001 oder Fax:TEL-0002")]
    [TestCase("(Tel:0791234567)", "(Tel:TEL-0001)")]
    public void A_phone_after_a_label_with_a_colon_is_a_phone(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("at 10:0123456789")]
    [TestCase("ratio 3:0123456789")]
    [TestCase("time 12:30:45 and 2026-12-01 08:00:00")]
    [TestCase("range 0123-456 and 12:30")]
    [TestCase("sum CHF 1'250.50, 4711, +5 %")]
    public void A_colon_after_a_digit_still_keeps_a_number_from_being_a_phone(string text)
    {
        Forward(text).ShouldNotContain("TEL-");
    }

    [TestCase("bis KW12 auf DE89 3704 0044 0532 0130 00 bitte", "bis KW12 auf IBAN-0001 bitte")]
    [TestCase("Ref AB12 CH93 0076 2011 6238 5295 7", "Ref AB12 IBAN-0001")]
    [TestCase("CH93 0076 2011 6238 5295 7 oder DE89 3704 0044 0532 0130 00", "IBAN-0001 oder IBAN-0002")]
    [TestCase("bis KW12 auf DE89370400440532013000", "bis KW12 auf IBAN-0001")]
    [TestCase("bis KW55 auf DE89 3704 0044 0532 0130 00", "bis IBAN-0001")]
    public void An_iban_behind_a_word_that_starts_like_one_is_found(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
        PseudonymPatterns.HoldsPersonalValue(text).ShouldBeTrue();
    }

    [TestCase("079.123.45.67", "TEL-0001")]
    [TestCase("Tel. 044.123.45.67.", "Tel. TEL-0001.")]
    [TestCase("Tel:079.123.45.67, abends", "Tel:TEL-0001, abends")]
    [TestCase("+41 79.123.45.67", "TEL-0001")]
    [TestCase("+41.79.123.45.67", "TEL-0001")]
    [TestCase("(079) 123.45.67", "(TEL-0001")]
    [TestCase("01.23.45.67.89", "TEL-0001")]
    [TestCase("079.1234567", "TEL-0001")]
    [TestCase("am 05.01.2027 079.123.45.67", "am 05.01.2027 TEL-0001")]
    [TestCase("079.123.45.67 01.12.2026", "TEL-0001 01.12.2026")]
    [TestCase("079.123.45.67 079.765.43.21", "TEL-0001")]
    [TestCase("12 079 123 45 67", "12 TEL-0001")]
    [TestCase("044/123 45 67 756.1234.5678.97", "TEL-0001 AHV-0001")]
    public void A_phone_with_dots_is_a_phone(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
        PseudonymPatterns.HoldsPersonalValue(text).ShouldBeTrue();
    }

    [TestCase("044 123 45 67: bitte anrufen", "TEL-0001: bitte anrufen")]
    [TestCase("079 123 45 67-Fax", "TEL-0001-Fax")]
    [TestCase("079 123 45 67/68", "TEL-0001")]
    [TestCase("079 123 45 67/Büro", "TEL-0001/Büro")]
    [TestCase("+41 44 123 45 67: Zentrale", "TEL-0001: Zentrale")]
    [TestCase("079 123 45 67_neu", "TEL-0001_neu")]
    public void A_sign_right_behind_a_phone_does_not_hide_it(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("044 123 45 67 08:00-12:00 Uhr", "TEL-0001 08:00-12:00 Uhr")]
    [TestCase("044 123 45 67 14:30 an", "TEL-0001 14:30 an")]
    [TestCase("+41 44 123 45 67 08:15", "TEL-0001 08:15")]
    [TestCase("044 123 45 67 - 08:00", "TEL-0001 - 08:00")]
    [TestCase("044 123 45 67 8.00-12.00 Uhr", "TEL-0001 8.00-12.00 Uhr")]
    [TestCase("044 123 45 67 8h30", "TEL-0001 8h30")]
    [TestCase("044 123 45 67 8.00 Uhr", "TEL-0001 8.00 Uhr")]
    [TestCase("044 123 45 67 8.30h", "TEL-0001 8.30h")]
    [TestCase("044 123 45 67 8.00 - 12.00", "TEL-0001 8.00 - 12.00")]
    [TestCase("0041 79 123 12.34", "TEL-0001")]
    [TestCase("0041 44 123 12.34", "TEL-0001")]
    [TestCase("+49 301 2345 10.15", "TEL-0001")]
    [TestCase("+41 79 12.12.12 14:30", "TEL-0001 14:30")]
    [TestCase("044 123 45 67:30", "TEL-0001:30")]
    [TestCase("+41 44 12.30 45 67 89", "TEL-0001")]
    public void A_time_behind_a_phone_is_no_part_of_it(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("Tel. 044 123 45 67 und ")]
    [TestCase("044 123 45 67 08:00-12:00 ")]
    [TestCase("08.15 09.30 ")]
    [TestCase("08.15-09.30 ")]
    [TestCase("01 02 03 ")]
    [TestCase("4111 1111 1111 1112 ")]
    public void A_long_text_full_of_numbers_stays_under_the_limit(string piece)
    {
        var text = string.Concat(Enumerable.Repeat(piece, LongTextChars / piece.Length));
        var pass = Stopwatch.StartNew();

        Forward(text);

        pass.ElapsedMilliseconds.ShouldBeLessThan(LongTextMilliseconds);
    }

    [TestCase("079 123 45 67Fax", "TEL-0001Fax")]
    [TestCase("+41 44 123 45 67Büro", "TEL-0001Büro")]
    [TestCase("044.123.45.67abends", "TEL-0001abends")]
    public void A_phone_right_in_front_of_a_letter_is_found(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("+41 79 12.12.12", "TEL-0001")]
    [TestCase("0041 79 12.12.12", "TEL-0001")]
    [TestCase("+41 79 123 45 67 01.12.2026", "TEL-0001 01.12.2026")]
    [TestCase("+41 79 12.12.12 01.12.2026", "TEL-0001 01.12.2026")]
    [TestCase("079 12.12.2026", "079 12.12.2026")]
    public void With_a_country_code_a_phone_wins_over_a_date(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("2027 4111 1111 1111 1111", "2027 REF-0001")]
    [TestCase("4111 1111 1111 1111 2027", "REF-0001 2027")]
    [TestCase("4111-1111-1111-1111", "REF-0001")]
    [TestCase("3782 822463 10005", "REF-0001")]
    [TestCase("4111 1111 1111 1111 5500 0000 0000 0004", "REF-0001 REF-0002")]
    public void A_card_number_next_to_other_groups_is_found(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("01234567-8901-4123-8123-0123456789ab")]
    public void An_id_is_not_cut_up_as_a_phone(string text)
    {
        Forward(text).ShouldNotContain("TEL-");
    }

    [TestCase("01.12.2026 - 05.12.2026")]
    [TestCase("01.12.2026 08.30")]
    [TestCase("01.12.26 - 05.12.26, 01.12. 02.12. 03.12.")]
    [TestCase("08.15 09.30 10.45 11.00")]
    [TestCase("08.15 09.30 10.45 11.00 12")]
    [TestCase("08.15-09.30 / 10.00-11.30")]
    [TestCase("Version 1.2.3, 0.1234567, 10.0.0.1, 192.168.100.200")]
    [TestCase("CHF 1.250.000.50, 05.50 1200.00 300.25")]
    public void Dates_times_amounts_and_versions_with_dots_are_no_phone(string text)
    {
        Forward(text).ShouldBe(text);
    }

    [Test]
    public void Nothing_that_was_masked_still_looks_like_a_value()
    {
        string[] pieces =
        [
            "079.123.45.67", "+41 79 123 45 67", "01.12.2026", "08.15", "KW12", "DE89 3704 0044 0532 0130 00", "CH93 0076 2011 6238 5295 7",
            "4711", "auf", "-", "/", "a@example.ch", "example.com/x", "12", "044/123 45 67", "756.1234.5678.97", "0", "+", "2027-01-01T08:00Z",
        ];
        string[] separators = [" ", ", ", "\n", ". ", "; "];
        var random = new Random(PieceSeed);
        for (var round = 0; round < PieceRounds; round++)
        {
            var text = string.Join(separators[random.Next(separators.Length)], Enumerable.Range(0, PiecesPerText).Select(_ => pieces[random.Next(pieces.Length)]));
            var masked = Forward(text);

            PseudonymPatterns.HoldsPersonalValue(masked).ShouldBeFalse($"{text} => {masked}");
        }
    }

    [TestCase("jürg.meier@gmx.ch", "MAIL-0001")]
    [TestCase("info@müller.de", "MAIL-0001")]
    [TestCase("Write to Zoë.Müller@exämple.org.", "Write to MAIL-0001.")]
    [TestCase("anna@example.ch", "MAIL-0001")]
    [TestCase("anna@example.net-Adresse", "MAIL-0001-Adresse")]
    [TestCase("anna@shop-example.co-op.net", "MAIL-0001")]
    public void A_mail_address_may_hold_letters_of_any_script(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("See example.com/pfad now", "See URL-0001 now")]
    [TestCase("go to shop.example.co.uk/a/b?c=1.", "go to URL-0001.")]
    [TestCase("(müller.de/seite)", "(URL-0001)")]
    public void A_web_address_without_a_scheme_is_found_when_it_has_a_path(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("see report.pdf and notes.txt")]
    [TestCase("version 1.2.3 and 1.5/2.0 and and/or")]
    [TestCase("e.g. this/that, i.e. so, km/h, 24/7")]
    [TestCase("file report.pdf, example.com alone")]
    [TestCase("mail anna@example.com/x")]
    public void Names_of_files_numbers_and_words_are_not_taken_for_a_web_address(string text)
    {
        Forward(text).ShouldNotContain("URL-");
    }

    [Test]
    public void The_pattern_match_prints_no_text()
    {
        var matches = PseudonymPatterns.Find("secret@example.ch");

        matches.ShouldHaveSingleItem().ToString().ShouldNotContain("secret");
    }
}
