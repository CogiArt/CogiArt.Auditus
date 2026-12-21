// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Api.Domain.Models;

/// <summary>
/// The installation day whose full start greeting was given, kept in the database so a restart of Auditus does not give it again. One
/// row at most (<see cref="Constants.SingleRowIds.StartGreetingDayMark"/>); no row while no full greeting was given or after it was given back.
/// </summary>
public class StartGreetingDayMark
{
    public int Id { get; set; }

    public DateOnly Day { get; set; }
}
