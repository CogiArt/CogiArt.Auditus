// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Pipes;
using CogiArt.Auditus.Api.Presentation.Hosting;
using Shouldly;

namespace CogiArt.Auditus.Tests.Presentation;

/// <summary>Only an anonymous pipe counts as one: a file, a device and a missing descriptor do not.</summary>
[TestFixture]
[Category("LinuxServer")]
[Platform(Include = "Linux")]
public class StandardOutputPipeTests
{
    private const string DescriptorFormat = "/proc/self/fd/{0}";

    [Test]
    public void An_anonymous_pipe_is_one()
    {
        using var pipe = new AnonymousPipeServerStream(PipeDirection.Out);

        StandardOutputPipe.IsPipe(string.Format(DescriptorFormat, pipe.SafePipeHandle.DangerousGetHandle())).ShouldBeTrue();
    }

    [Test]
    public void A_file_a_device_and_nothing_are_none()
    {
        var path = Path.GetTempFileName();
        try
        {
            using var file = File.OpenWrite(path);
            using var device = File.OpenHandle("/dev/null");

            StandardOutputPipe.IsPipe(string.Format(DescriptorFormat, file.SafeFileHandle.DangerousGetHandle())).ShouldBeFalse();
            StandardOutputPipe.IsPipe(string.Format(DescriptorFormat, device.DangerousGetHandle())).ShouldBeFalse();
            StandardOutputPipe.IsPipe(string.Format(DescriptorFormat, int.MaxValue)).ShouldBeFalse();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
