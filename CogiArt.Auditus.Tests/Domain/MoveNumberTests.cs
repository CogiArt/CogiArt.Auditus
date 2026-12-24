// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Services;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

[TestFixture]
public class MoveNumberTests
{
    private const string Written = "0b6f4c1e-5d2a-4f37-9a8b-c3d4e5f60718";

    [Test]
    public void The_one_form_is_read_and_written_back()
    {
        MoveNumber.TryParse(Written, out var number).ShouldBeTrue();

        MoveNumber.Text(number).ShouldBe(Written);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0B6F4C1E-5D2A-4F37-9A8B-C3D4E5F60718")]
    [TestCase("0b6f4c1e5d2a4f379a8bc3d4e5f60718")]
    [TestCase("{0b6f4c1e-5d2a-4f37-9a8b-c3d4e5f60718}")]
    [TestCase(" 0b6f4c1e-5d2a-4f37-9a8b-c3d4e5f60718")]
    [TestCase("0b6f4c1e-5d2a-4f37-9a8b-c3d4e5f60718\n")]
    [TestCase("00000000-0000-0000-0000-000000000000")]
    [TestCase("--confirm")]
    public void Every_other_text_is_refused(string? text) => MoveNumber.TryParse(text, out _).ShouldBeFalse();
}
