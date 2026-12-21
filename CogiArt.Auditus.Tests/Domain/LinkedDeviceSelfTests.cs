// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.Api.Domain.Models;
using CogiArt.Auditus.Tests.LinkedDevices;
using Shouldly;

namespace CogiArt.Auditus.Tests.Domain;

[TestFixture]
public class LinkedDeviceSelfTests
{
    private const string OwnName = "Owner Name-Marker-3f8a";
    private const string PhoneLast2 = "42";

    [Test]
    public void The_string_form_shows_neither_the_key_nor_the_name_nor_the_digits()
    {
        var text = new LinkedDeviceSelf(LinkedDeviceTestData.SelfKey, OwnName, PhoneLast2).ToString();

        text.ShouldNotContain(LinkedDeviceTestData.SelfKey);
        text.ShouldNotContain(OwnName);
        text.ShouldNotContain(PhoneLast2);
    }
}
