using System.Net;
using HEAL.HeuristicLib.Server;
using static HEAL.HeuristicLib.Tests.Server.FakePlatform;

namespace HEAL.HeuristicLib.Tests.Server;

// The platform loses and repeats what cannot be lost on purpose otherwise.
public sealed class LostProgramScenarios
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AProgramThatWasGivenUpCannotChangeTheRunOfItsSuccessor()
    {
        await using var server = await FakePlatform.StartAsync();
        var run = await server.SubmitAsync();
        var lost = await server.LaunchedAsync(1);
        (await server.BeginAsync(lost)).ShouldBe(1);
        (await server.SendAsync(lost, 1, 1, Rows(1, 9))).ShouldBe(HttpStatusCode.NoContent);

        server.Change(lost, ProgramState.Lost, "The computer does not answer.");
        var successor = await server.LaunchedAsync(2);
        ((string)(await server.Http.GetAsync(run))["message"]!).ShouldBeNull();
        (await server.BeginAsync(successor)).ShouldBe(2);
        (await server.SendAsync(successor, 2, 1, Rows(1, 5))).ShouldBe(HttpStatusCode.NoContent);

        // The computer was only unreachable, and its program is still there.
        (await server.SendAsync(lost, 1, 2, Rows(2, 1))).ShouldBe(HttpStatusCode.Gone);
        (await server.BeginAsync(lost)).ShouldBeNull();
        (await server.RowsAsync(run)).ShouldBe("[[1,5]]");
        (await server.SendAsync(successor, 2, 2, Rows(2, 4), End("completed"))).ShouldBe(HttpStatusCode.NoContent);
        ((string)(await server.Http.GetAsync(run))["status"]!).ShouldBe("completed");
        (await server.RowsAsync(run)).ShouldBe("[[1,5],[2,4]]");
        (await server.RemovedAsync()).ShouldBe([lost.Name, successor.Name], ignoreOrder: true);
    }

    [Fact]
    public async Task MessagesThatAProgramRepeatsAreStoredOnce()
    {
        await using var server = await FakePlatform.StartAsync();
        var run = await server.SubmitAsync();
        var program = await server.LaunchedAsync(1);
        await server.BeginAsync(program);

        // The answer to the first and the last request did not arrive.
        (await server.SendAsync(program, 1, 1, Rows(1, 9))).ShouldBe(HttpStatusCode.NoContent);
        (await server.SendAsync(program, 1, 1, Rows(1, 9))).ShouldBe(HttpStatusCode.NoContent);
        (await server.SendAsync(program, 1, 2, Rows(2, 8), End("completed"))).ShouldBe(HttpStatusCode.NoContent);
        (await server.SendAsync(program, 1, 2, Rows(2, 8), End("completed"))).ShouldBe(HttpStatusCode.NoContent);

        (await server.RowsAsync(run)).ShouldBe("[[1,9],[2,8]]");
        (await server.Http.GetAsync($"{run}/history")).AsArray().Count.ShouldBe(3);
    }

    [Fact]
    public async Task ARunThatLosesEveryProgramFailsInsteadOfStartingForever()
    {
        await using var server = await FakePlatform.StartAsync("--Limits:Attempts=2");
        var run = await server.SubmitAsync();
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var program = await server.LaunchedAsync(attempt);
            await server.BeginAsync(program);
            server.Change(program, ProgramState.Lost, "The computer failed.");
        }

        var info = await server.Http.WaitForEndAsync(run);
        ((string)info["status"]!).ShouldBe("failed");
        ((string)info["message"]!).ShouldStartWith("The computer failed.");

        // The wish of a user counts more than the history.
        await server.Http.PostAsync($"{run}/restart");
        (await server.BeginAsync(await server.LaunchedAsync(3))).ShouldBe(3);
    }

    [Fact]
    public async Task ARunWhosePlaceThePlatformTookAwayWaitsWithoutLosingAnAttempt()
    {
        await using var server = await FakePlatform.StartAsync("--Limits:Attempts=1");
        var run = await server.SubmitAsync();
        var program = await server.LaunchedAsync(1);
        await server.BeginAsync(program);
        await server.SendAsync(program, 1, 1, Rows(1, 9));

        server.Change(program, ProgramState.Waiting, "The run waits for its turn.");
        server.Clock.Advance(TimeSpan.FromMinutes(1));
        await server.Http.WaitForAsync(run, info => (string)info["status"]! == "queued");
        (await server.RowsAsync(run)).ShouldBe("[]");

        // The platform starts the same program again.
        server.Change(program, ProgramState.Running, null);
        (await server.BeginAsync(program)).ShouldBe(2);
        (await server.SendAsync(program, 2, 1, Rows(1, 9), End("completed"))).ShouldBe(HttpStatusCode.NoContent);
        ((string)(await server.Http.GetAsync(run))["status"]!).ShouldBe("completed");
        server.Launches.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AProgramThatThePlatformForgotStartsAgainAfterAWhile()
    {
        await using var server = await FakePlatform.StartAsync();
        await server.SubmitAsync();
        var program = await server.LaunchedAsync(1);

        await server.RemoveAsync(program.Name, Cancellation);
        // A platform can need a moment to list a new program, so the server does not react at once.
        await server.CheckAsync();
        server.Launches.Count.ShouldBe(1);
        server.Clock.Advance(TimeSpan.FromMinutes(1));
        await server.CheckAsync();
        server.Clock.Advance(TimeSpan.FromMinutes(1));

        (await server.LaunchedAsync(2)).Token.ShouldNotBe(program.Token);
    }

    [Fact]
    public async Task ProjectsShareTheComputerWhateverTheySubmit()
    {
        await using var server = await FakePlatform.StartAsync("--Launcher:Cores=4");
        for (var i = 0; i < 6; i++)
            await server.SubmitAsync("large");
        await server.LaunchedAsync(4);
        await server.SubmitAsync("small");
        await server.SubmitAsync("small");

        // Each place that becomes free goes to the project that has less.
        var first = server.Launches[0];
        await server.BeginAsync(first);
        await server.SendAsync(first, 1, 1, End("completed"));

        (await server.LaunchedAsync(5)).Project.ShouldBe("small");
    }

    [Fact]
    public async Task AProgramThatRepeatsItsFirstRequestGetsTheSameAttempt()
    {
        await using var server = await FakePlatform.StartAsync("--Limits:Attempts=1");
        var run = await server.SubmitAsync();
        var program = await server.LaunchedAsync(1);

        // The answer to the first request did not arrive.
        (await server.BeginAsync(program, "first")).ShouldBe(1);
        (await server.BeginAsync(program, "first")).ShouldBe(1);
        (await server.SendAsync(program, 1, 1, Rows(1, 9))).ShouldBe(HttpStatusCode.NoContent);

        // The platform started another program with the same token, and this run has no more attempts.
        (await server.BeginAsync(program, "second")).ShouldBeNull();
        ((string)(await server.Http.GetAsync(run))["status"]!).ShouldBe("failed");
    }

    [Fact]
    public async Task ThePlatformGetsMoreTimeWithEachRunThatItDoesNotStart()
    {
        await using var server = await FakePlatform.StartAsync();
        server.Refusal = "The disk is full.";
        var run = await server.SubmitAsync();

        await server.LaunchedAsync(1);
        var waiting = await server.Http.WaitForAsync(run, info => info["message"] is not null);
        ((string)waiting["status"]!).ShouldBe("queued");
        ((string)waiting["message"]!).ShouldContain("The disk is full.");
        await server.CheckAsync();
        server.Launches.Count.ShouldBe(1);

        var launches = 1;
        foreach (var seconds in new[] { 5, 20, 80, 320 })
        {
            server.Clock.Advance(TimeSpan.FromSeconds(seconds));
            await server.LaunchedAsync(++launches);
        }
        ((string)(await server.Http.WaitForEndAsync(run))["status"]!).ShouldBe("failed");

        // A user who has cleaned up does not have to wait.
        server.Refusal = null;
        await server.Http.PostAsync($"{run}/restart");
        (await server.BeginAsync(await server.LaunchedAsync(6))).ShouldBe(1);
    }

    [Fact]
    public async Task ARunThatFinishedWhileTheServerWasAwayIsNotLate()
    {
        await using var server = await FakePlatform.StartAsync();
        var run = await server.SubmitAsync(maximumSeconds: 60);
        var program = await server.LaunchedAsync(1);
        await server.BeginAsync(program);

        server.Clock.Advance(TimeSpan.FromHours(1));
        await server.CheckAsync();

        (await server.SendAsync(program, 1, 1, End("completed"))).ShouldBe(HttpStatusCode.NoContent);
        ((string)(await server.Http.GetAsync(run))["status"]!).ShouldBe("completed");
    }

    [Fact]
    public async Task AProgramThatIgnoresItsTimeLimitIsEnded()
    {
        await using var server = await FakePlatform.StartAsync();
        var run = await server.SubmitAsync(maximumSeconds: 60);
        var program = await server.LaunchedAsync(1);
        await server.BeginAsync(program);

        // The server looks after the run all the time.
        for (var i = 0; i < 9; i++)
        {
            server.Clock.Advance(TimeSpan.FromSeconds(15));
            await server.CheckAsync();
        }

        var info = await server.Http.WaitForEndAsync(run);
        ((string)info["status"]!).ShouldBe("canceled");
        ((string)info["message"]!).ShouldContain("limit of 60 seconds");
        (await server.RemovedAsync()).ShouldBe([program.Name]);
    }

    [Fact]
    public async Task AnImageCanWaitForItsPlaceAsLongAsItNeeds()
    {
        await using var server = await FakePlatform.StartWithUnknownImageAsync();
        var program = await server.LaunchedAsync(1);
        server.Change(program, ProgramState.Waiting, "The cluster loads the image.");
        for (var i = 0; i < 4; i++)
        {
            server.Clock.Advance(TimeSpan.FromMinutes(10));
            await server.CheckAsync();
        }

        var image = (await server.Http.GetAsync("/images")).AsArray().ShouldHaveSingleItem()!;
        ((string)image["status"]!).ShouldBe("checking");
        ((string)image["message"]!).ShouldBe("The cluster loads the image.");

        server.Change(program, ProgramState.Running);
        (await server.DescribeAsync(program)).ShouldBe(HttpStatusCode.NoContent);
        ((string)(await server.Http.GetAsync("/images"))[0]!["status"]!).ShouldBe("ready");
    }

    [Fact]
    public async Task WhatGoesWrongWithOneProgramDoesNotAffectTheOthers()
    {
        await using var server = await FakePlatform.StartAsync();
        var runs = new[] { await server.SubmitAsync(), await server.SubmitAsync() };
        await server.LaunchedAsync(2);
        server.Stuck = server.Launches[0].Name;

        foreach (var run in runs)
            (await server.Http.PostAsync($"{run}/cancel")).ShouldBe(HttpStatusCode.Accepted);

        (await server.RemovedAsync()).ShouldBe([server.Launches[1].Name]);
    }

    [Fact]
    public async Task ThePrintedTextOfAProgramCanContainAnything()
    {
        await using var server = await FakePlatform.StartAsync();
        var run = await server.SubmitAsync();
        var program = await server.LaunchedAsync(1);

        // A null character, and an emoji that a limit cut in two.
        server.Change(program, ProgramState.Ended, "It\0 ended \uD83D");

        ((string)(await server.Http.WaitForEndAsync(run))["message"]!).ShouldBe("It ended \uFFFD");
    }
}
