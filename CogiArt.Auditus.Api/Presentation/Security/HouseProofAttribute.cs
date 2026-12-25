// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Mvc;

namespace CogiArt.Auditus.Api.Presentation.Security;

/// <summary>Gives a controller action the proof step (<see cref="HouseProofFilter"/>).</summary>
public sealed class HouseProofAttribute : TypeFilterAttribute, IHouseProofStep
{
    // Behind the other action filters, so a request the IT lock refuses asks the other app nothing.
    private const int RunsLast = 1;

    public HouseProofAttribute()
        : base(typeof(HouseProofFilter))
    {
        Order = RunsLast;
    }
}
