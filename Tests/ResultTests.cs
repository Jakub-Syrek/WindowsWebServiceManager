namespace WindowsWebServiceManager.Tests;

using System;
using WindowsWebServiceManager.Common;
using Xunit;

public class ResultTests
{
    [Fact]
    public void Generic_Match_invokes_success_path_with_value()
    {
        Result<int> r = new Result<int>.Success(42);
        var output = r.Match(v => $"ok {v}", (_, m) => $"fail {m}");
        Assert.Equal("ok 42", output);
    }

    [Fact]
    public void Generic_Match_invokes_failure_path_with_message()
    {
        Result<int> r = new Result<int>.Failure(new InvalidOperationException("boom"), "oops");
        var output = r.Match(_ => "ok", (_, m) => $"fail {m}");
        Assert.Equal("fail oops", output);
    }

    [Fact]
    public void Generic_Bind_chains_on_success()
    {
        Result<int> r = new Result<int>.Success(2);
        Result<int> next = r.Bind(v => (Result<int>)new Result<int>.Success(v * 10));
        Assert.Equal(20, Assert.IsType<Result<int>.Success>(next).Value);
    }

    [Fact]
    public void Generic_Bind_short_circuits_on_failure()
    {
        var ex = new InvalidOperationException("x");
        Result<int> r = new Result<int>.Failure(ex, "nope");
        Result<int> next = r.Bind(v => (Result<int>)new Result<int>.Success(v + 1));
        var f = Assert.IsType<Result<int>.Failure>(next);
        Assert.Equal("nope", f.Message);
        Assert.Same(ex, f.Exception);
    }

    [Fact]
    public void Generic_Tap_invokes_only_matching_side()
    {
        Result<string> ok = new Result<string>.Success("hi");
        Result<string> fail = new Result<string>.Failure(new Exception(), "bad");

        string? successSeen = null;
        string? failureSeen = null;

        ok.Tap(v => successSeen = v, (_, m) => failureSeen = m);
        Assert.Equal("hi", successSeen);
        Assert.Null(failureSeen);

        successSeen = null;
        fail.Tap(_ => successSeen = "X", (_, m) => failureSeen = m);
        Assert.Null(successSeen);
        Assert.Equal("bad", failureSeen);
    }

    [Fact]
    public void NonGeneric_Ok_is_success()
    {
        var r = Result.Ok();
        Assert.True(r.IsSuccess);
        Assert.False(r.IsFailure);
        Assert.IsType<Result.Success>(r);
    }

    [Fact]
    public void NonGeneric_Fail_with_message_wraps_into_InvalidOperationException()
    {
        var r = Result.Fail("nope");
        var f = Assert.IsType<Result.Failure>(r);
        Assert.Equal("nope", f.Message);
        Assert.IsType<InvalidOperationException>(f.Exception);
    }

    [Fact]
    public void NonGeneric_Match_routes_correctly()
    {
        Assert.Equal("ok", Result.Ok().Match(() => "ok", (_, m) => $"fail {m}"));
        Assert.Equal("fail bad",
            Result.Fail("bad").Match(() => "ok", (_, m) => $"fail {m}"));
    }
}
