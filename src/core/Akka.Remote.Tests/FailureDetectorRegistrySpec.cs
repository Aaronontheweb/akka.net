//-----------------------------------------------------------------------
// <copyright file="FailureDetectorRegistrySpec.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Akka.Remote.Tests
{
    public class FailureDetectorRegistrySpec
    {
        [Fact]
        public void FailureDetectorRegistry_must_mark_node_as_available_after_a_series_of_successful_heartbeats()
        {
            var timeIntervals = new List<long>() {0L, 1000L, 100L, 100L};
            var fd =
                FailureDetectorSpecHelpers.CreateFailureDetectorRegistry(
                    clock: FailureDetectorSpecHelpers.FakeTimeGenerator(timeIntervals));

            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            Assert.True(fd.IsAvailable("resource1"));
        }

        [Fact]
        public void FailureDetectorRegistry_must_mark_node_as_dead_if_heartbeats_are_missed()
        {
            var timeIntervals = new List<long>() { 0L, 1000L, 100L, 100L, 4000L, 3000L };
            var fd =
                FailureDetectorSpecHelpers.CreateFailureDetectorRegistry(
                    clock: FailureDetectorSpecHelpers.FakeTimeGenerator(timeIntervals));

            fd.Heartbeat("resource1"); //0
            fd.Heartbeat("resource1"); //1000
            fd.Heartbeat("resource1"); //1100
            Assert.True(fd.IsAvailable("resource1")); //1200
            fd.Heartbeat("resource2"); //5200, but unrelated resource
            Assert.False(fd.IsAvailable("resource1"));
        }

        [Fact]
        public void FailureDetectorRegistry_must_accept_some_configured_missing_heartbeats()
        {
            var timeIntervals = new List<long>() { 0, 1000, 1000, 1000, 4000, 1000, 1000 };
            var fd =
                FailureDetectorSpecHelpers.CreateFailureDetectorRegistry(8.0d, 1000, TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(3), //changed to 3 seconds
                TimeSpan.FromSeconds(1), FailureDetectorSpecHelpers.FakeTimeGenerator(timeIntervals));

            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            Assert.True(fd.IsAvailable("resource1"));
            fd.Heartbeat("resource1");
            Assert.True(fd.IsAvailable("resource1"));
        }

        [Fact]
        public void FailureDetectorRegistry_must_fail_after_configured_acceptable_missing_heartbeats()
        {
            var timeIntervals = new List<long>() { 0, 1000, 1000, 1000, 1000, 1000, 500, 500, 5000 };
            var fd =
                FailureDetectorSpecHelpers.CreateFailureDetectorRegistry(8.0d, 1000, TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(3), //changed to 3 seconds
                TimeSpan.FromSeconds(1), FailureDetectorSpecHelpers.FakeTimeGenerator(timeIntervals));

            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            Assert.True(fd.IsAvailable("resource1"));
            fd.Heartbeat("resource1");
            Assert.False(fd.IsAvailable("resource1"));
        }

        [Fact]
        public void FailureDetectorRegistry_must_mark_node_as_available_after_explicit_removal_of_connection()
        {
            var timeIntervals = new List<long>() { 0, 1000, 100, 100, 100 };
            var fd =
                FailureDetectorSpecHelpers.CreateFailureDetectorRegistry(
                    clock: FailureDetectorSpecHelpers.FakeTimeGenerator(timeIntervals));

            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            fd.Heartbeat("resource1");
            Assert.True(fd.IsAvailable("resource1"));
            fd.Remove("resource1");
            Assert.True(fd.IsAvailable("resource1"));
        }

        [Fact]
        public void FailureDetectorRegistry_must_mark_node_as_available_after_explicit_removal_of_connection_and_receiving_heartbeat_again
            ()
        {
            var timeIntervals = new List<long>() { 0, 1000, 100, 1100, 1100, 1100, 1100, 1100, 100 };
            var fd =
                FailureDetectorSpecHelpers.CreateFailureDetectorRegistry(
                    clock: FailureDetectorSpecHelpers.FakeTimeGenerator(timeIntervals));

            Assert.False(fd.IsMonitoring("resource1"));
            fd.Heartbeat("resource1"); //0
            fd.Heartbeat("resource1"); //1000
            fd.Heartbeat("resource1"); //1100
            Assert.True(fd.IsAvailable("resource1")); //2200
            Assert.True(fd.IsMonitoring("resource1"));

            fd.Remove("resource1");

            Assert.False(fd.IsMonitoring("resource1"));
            Assert.True(fd.IsAvailable("resource1")); //3300

            //receives a heartbeat from an explicitly removed node
            fd.Heartbeat("resource1"); //4400
            fd.Heartbeat("resource1"); //5500
            fd.Heartbeat("resource1"); //6600

            Assert.True(fd.IsAvailable("resource1")); //6700
            Assert.True(fd.IsMonitoring("resource1"));
        }

        [Fact(DisplayName = "Remove must not be undone by a concurrent first heartbeat for another resource")]
        public async Task Should_KeepResourceRemoved_When_FirstHeartbeatForAnotherResourceRunsConcurrently()
        {
            const int rounds = 200;
            const int removedPerRound = 50;
            const int heartbeatThreads = 2;
            const int newResourcesPerThread = 50;

            for (var round = 0; round < rounds; round++)
            {
                var fd = FailureDetectorSpecHelpers.CreateFailureDetectorRegistry();
                var removed = Enumerable.Range(0, removedPerRound).Select(i => $"removed-{i}").ToArray();
                foreach (var resource in removed)
                    fd.Heartbeat(resource);

                using var start = new Barrier(heartbeatThreads + 1);

                // every Heartbeat here takes the first-heartbeat path, because each resource is new
                var heartbeaters = Enumerable.Range(0, heartbeatThreads).Select(t => Task.Factory.StartNew(() =>
                {
                    start.SignalAndWait();
                    for (var i = 0; i < newResourcesPerThread; i++)
                        fd.Heartbeat($"new-{t}-{i}");
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));

                var remover = Task.Factory.StartNew(() =>
                {
                    start.SignalAndWait();
                    foreach (var resource in removed)
                        fd.Remove(resource);
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

                await Task.WhenAll(heartbeaters.Append(remover));

                var resurrected = removed.Where(r => fd.GetFailureDetector(r) != null).ToArray();
                Assert.True(resurrected.Length == 0,
                    $"Round {round}: removed resources came back: [{string.Join(", ", resurrected)}]");

                for (var t = 0; t < heartbeatThreads; t++)
                {
                    for (var i = 0; i < newResourcesPerThread; i++)
                        Assert.True(fd.IsMonitoring($"new-{t}-{i}"), $"Round {round}: new-{t}-{i} is not monitored");
                }
            }
        }
    }
}

