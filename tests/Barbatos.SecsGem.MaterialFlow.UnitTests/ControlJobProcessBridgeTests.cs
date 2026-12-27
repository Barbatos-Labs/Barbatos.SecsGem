// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.ProcessJobs;

namespace Barbatos.SecsGem.MaterialFlow.UnitTests;

/// <summary>A control job and the process jobs it lists: which starts next, what an ending reaches, and when it is over.</summary>
public sealed class ControlJobProcessBridgeTests
{
    private const string Lot = "CJ-1";

    private sealed record Machine(ProcessJobManager Processes, ControlJobManager Controls, ControlJobProcessBridge Bridge)
    {
        public ControlJob Job => Controls.Find(Lot)!;

        public ProcessJobState? State(string processJobId) => Processes.Find(processJobId)?.State;

        public void Create(params string[] processJobIds)
        {
            foreach (var processJobId in processJobIds)
            {
                Assert.True(Processes.Create(new ProcessJobDefinition { ProcessJobId = processJobId, RecipeId = "RECIPE-7" }).IsAccepted);
            }
        }

        /// <summary>Puts a queued process job in a state it can be in.</summary>
        public void Put(string processJobId, ProcessJobState state)
        {
            ProcessJobResult Must(ProcessJobResult result)
            {
                Assert.True(result.IsAccepted, result.Reason);
                return result;
            }

            if (state is ProcessJobState.Queued)
            {
                return;
            }

            if (state is ProcessJobState.WaitingForStart)
            {
                Must(Processes.SetStartMethod(processJobId, startsAutomatically: false));
            }

            Must(Processes.BeginSetup(processJobId));

            if (state is ProcessJobState.SettingUp)
            {
                return;
            }

            Must(Processes.SetupComplete(processJobId));

            if (state is ProcessJobState.Pausing or ProcessJobState.Paused)
            {
                Must(Processes.Pause(processJobId));
            }

            _ = state switch
            {
                ProcessJobState.Paused => Must(Processes.PauseComplete(processJobId)),
                ProcessJobState.Stopping => Must(Processes.Stop(processJobId)),
                ProcessJobState.Aborting => Must(Processes.Abort(processJobId)),
                ProcessJobState.ProcessComplete => Must(Processes.MaterialProcessed(processJobId)),
                _ => null,
            };

            Assert.Equal(state, State(processJobId));
        }

        public void Run(string processJobId) => Put(processJobId, ProcessJobState.ProcessComplete);
    }

    private static ControlJobProcessing[] Listing(params string[] processJobIds)
        => [.. processJobIds.Select(static id => new ControlJobProcessing(id))];

    [Fact]
    public void A_paused_lot_keeps_the_process_jobs_that_run_and_may_change_the_others()
    {
        var machine = Build(["PJ-1", "PJ-2", "PJ-3", "PJ-4"]);

        machine.Create("PJ-5", "PJ-6");
        machine.Run("PJ-1");
        machine.Put("PJ-2", ProcessJobState.Processing);
        machine.Put("PJ-6", ProcessJobState.Processing);

        ServiceError? Says(params string[] processJobIds)
            => machine.Bridge.Check(Lot, new ControlJobProperties { Processing = Listing(processJobIds) });

        // The one that is over may go, one that is queued may, and another may come in.
        Assert.Null(Says("PJ-1", "PJ-2", "PJ-3", "PJ-4"));
        Assert.Null(Says("PJ-2", "PJ-5"));
        Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, Says("PJ-1", "PJ-3")?.Code);

        // Not one that is running already, and a change of something else asks nothing of them.
        Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, Says("PJ-2", "PJ-6")?.Code);
        Assert.Null(machine.Bridge.Check(Lot, new ControlJobProperties { DataCollectionPlan = "PLAN" }));
    }

    [Fact]
    public void A_process_job_is_as_far_as_its_attribute_says()
    {
        var machine = Build(["PJ-1", "PJ-2", "PJ-3", "PJ-4"]);

        machine.Put("PJ-1", ProcessJobState.Paused);
        machine.Run("PJ-2");
        machine.Put("PJ-3", ProcessJobState.Aborting);
        Assert.True(machine.Processes.AbortComplete("PJ-3").IsAccepted);

        Assert.Equal(new ControlJobProcessStatus(7, IsFinished: false), machine.Bridge.Status("PJ-1"));
        Assert.Equal(new ControlJobProcessStatus(4, IsFinished: true), machine.Bridge.Status("PJ-2"));
        Assert.Equal(new ControlJobProcessStatus(11, IsFinished: true), machine.Bridge.Status("PJ-3"));
        Assert.Equal(new ControlJobProcessStatus(0, IsFinished: false), machine.Bridge.Status("PJ-4"));
        Assert.Null(machine.Bridge.Status("PJ-9"));
        Assert.Throws<ArgumentNullException>(() => machine.Bridge.Status(null!));
    }

    /// <summary>A running control job over some process jobs that are all queued.</summary>
    private static Machine Build(
        string[] processJobIds,
        ControlJobProcessOrder order = ControlJobProcessOrder.List,
        ControlJobProcessOptions? options = null,
        ControlJobState state = ControlJobState.Executing,
        bool attach = true)
    {
        var processes = new ProcessJobManager();
        var controls = new ControlJobManager();
        var machine = new Machine(processes, controls, new ControlJobProcessBridge(processes, controls, options));

        if (attach)
        {
            machine.Bridge.Attach();
        }

        machine.Create(processJobIds);
        Assert.True(controls.Create(Lot, new ControlJobProperties
        {
            Processing = Listing(processJobIds),
            ProcessOrder = order,
            StartMethod = state is ControlJobState.WaitingForStart ? ControlJobStartMethod.HostInitiated : ControlJobStartMethod.Automatic,
        }).IsAccepted);

        if (state is not ControlJobState.Queued)
        {
            Assert.True(controls.Select(Lot).IsAccepted);
        }

        if (state is not (ControlJobState.Queued or ControlJobState.Selected))
        {
            Assert.True(controls.MaterialReady(Lot).IsAccepted);
        }

        if (state is ControlJobState.Paused)
        {
            Assert.True(controls.Pause(Lot).IsAccepted);
        }

        Assert.Equal(state, machine.Job.State);

        return machine;
    }

    // ------------------------------------------------------------------ the next one

    [Fact]
    public void A_control_job_runs_its_process_jobs_in_order_and_ends_with_the_last()
    {
        var machine = Build(["PJ-B", "PJ-A"]);

        // One nobody put in this control job is not its business, even at the head of the queue.
        machine.Create("PJ-OTHER");
        Assert.True(machine.Processes.Reorder(["PJ-OTHER", "PJ-A", "PJ-B"]).IsAccepted);

        var first = machine.Bridge.BeginNext(Lot);

        Assert.True(first.IsAccepted, first.Reason);
        Assert.Equal(Lot, first.ControlJobId);
        Assert.Equal(["PJ-B"], first.ProcessJobs);
        Assert.Empty(first.Refused);
        Assert.Equal(ProcessJobState.SettingUp, machine.State("PJ-B"));

        // Whether there is room for two at a time is the machine's to say.
        Assert.Equal(["PJ-A"], machine.Bridge.BeginNext(Lot).ProcessJobs);
        Assert.Empty(machine.Bridge.BeginNext(Lot).ProcessJobs);
        Assert.Equal(ControlJobState.Executing, machine.Job.State);

        Assert.True(machine.Processes.SetupComplete("PJ-A").IsAccepted);
        Assert.True(machine.Processes.MaterialProcessed("PJ-A").IsAccepted);
        Assert.Equal(ControlJobState.Executing, machine.Job.State);

        Assert.True(machine.Processes.SetupComplete("PJ-B").IsAccepted);
        Assert.True(machine.Processes.MaterialProcessed("PJ-B").IsAccepted);
        Assert.Equal((ControlJobState.Completed, ControlJobCompletion.Completed), (machine.Job.State, machine.Job.Completion));
        Assert.Equal(ProcessJobState.Queued, machine.State("PJ-OTHER"));
    }

    [Theory]
    [InlineData(ControlJobProcessOrder.List, "", "PJ-1")]
    [InlineData(ControlJobProcessOrder.Arrival, "PJ-2", "PJ-1")]
    [InlineData(ControlJobProcessOrder.Optimize, "PJ-2", "PJ-1")]
    public void A_process_job_waits_for_its_material_and_only_a_list_makes_the_others_wait_too(
        ControlJobProcessOrder order,
        string expected,
        string waiting)
    {
        HashSet<string> ready = ["PJ-2"];
        var machine = Build(
            ["PJ-1", "PJ-2", "PJ-3"],
            order,
            new ControlJobProcessOptions { MaterialIsReady = job => ready.Contains(job.ProcessJobId) });

        var answer = machine.Bridge.BeginNext(Lot);

        Assert.True(answer.IsAccepted);
        Assert.Equal(expected.Length == 0 ? [] : [expected], answer.ProcessJobs);
        Assert.Equal([waiting], answer.Refused.Keys);
        Assert.Contains("material", answer.Refused[waiting], StringComparison.Ordinal);
        Assert.Equal(ProcessJobState.Queued, machine.State("PJ-1"));

        ready.Add("PJ-1");
        Assert.Equal(["PJ-1"], machine.Bridge.BeginNext(Lot).ProcessJobs);
    }

    [Theory]
    [InlineData(ControlJobState.Queued)]
    [InlineData(ControlJobState.Selected)]
    [InlineData(ControlJobState.WaitingForStart)]
    [InlineData(ControlJobState.Paused)]
    public void Only_an_executing_control_job_starts_process_jobs(ControlJobState state)
    {
        var machine = Build(["PJ-1"], state: state);
        var answer = machine.Bridge.BeginNext(Lot);

        Assert.False(answer.IsAccepted);
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, answer.Error!.Code);
        Assert.Contains(state.ToString(), answer.Reason, StringComparison.Ordinal);
        Assert.Equal(ProcessJobState.Queued, machine.State("PJ-1"));
    }

    [Fact]
    public void A_control_job_that_is_being_stopped_starts_nothing_more()
    {
        var machine = Build(["PJ-1", "PJ-2"]);

        machine.Put("PJ-1", ProcessJobState.Processing);
        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(ControlJobState.Executing, machine.Job.State);

        var answer = machine.Bridge.BeginNext(Lot);

        Assert.False(answer.IsAccepted);
        Assert.Contains("being ended", answer.Reason, StringComparison.Ordinal);
        Assert.Equal(ProcessJobState.Queued, machine.State("PJ-2"));
    }

    [Fact]
    public void A_stop_that_comes_while_the_material_is_looked_at_is_not_lost()
    {
        Machine? machine = null;
        machine = Build(["PJ-1"], options: new ControlJobProcessOptions
        {
            MaterialIsReady = _ => machine!.Bridge.Command(Lot, ControlJobCommand.Pause).IsAccepted,
        });

        Assert.Contains(nameof(ControlJobState.Paused), machine.Bridge.BeginNext(Lot).Reason, StringComparison.Ordinal);
        Assert.Equal(ProcessJobState.Queued, machine.State("PJ-1"));
    }

    [Fact]
    public void A_process_job_that_was_taken_in_the_meantime_is_reported()
    {
        Machine? machine = null;
        machine = Build(["PJ-1"], options: new ControlJobProcessOptions
        {
            MaterialIsReady = job => machine!.Processes.BeginSetup(job.ProcessJobId).IsAccepted,
        });

        var answer = machine.Bridge.BeginNext(Lot);

        Assert.True(answer.IsAccepted);
        Assert.Empty(answer.ProcessJobs);
        Assert.Contains(nameof(ProcessJobState.SettingUp), answer.Refused["PJ-1"], StringComparison.Ordinal);
    }

    // --------------------------------------------------------------------- the ending

    [Theory]
    [InlineData(ProcessJobState.SettingUp, ProcessJobState.Stopping, ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.WaitingForStart, ProcessJobState.Stopping, ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.Processing, ProcessJobState.Stopping, ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.Pausing, ProcessJobState.Stopping, ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.Paused, ProcessJobState.Stopping, ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.Stopping, ProcessJobState.Stopping, ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.Aborting, ProcessJobState.Aborting, ProcessJobState.Aborting)]
    [InlineData(ProcessJobState.ProcessComplete, ProcessJobState.ProcessComplete, ProcessJobState.ProcessComplete)]
    public void An_ending_reaches_each_process_job_as_what_it_is(
        ProcessJobState from,
        ProcessJobState stopped,
        ProcessJobState aborted)
    {
        foreach (var (command, expected) in new[] { (ControlJobCommand.Stop, stopped), (ControlJobCommand.Abort, aborted) })
        {
            // The second one keeps the control job from being over before the first is looked at.
            var machine = Build(["PJ-1", "PJ-2"]);

            machine.Put("PJ-2", ProcessJobState.Processing);
            machine.Put("PJ-1", from);

            var answer = machine.Bridge.Command(Lot, command);

            Assert.True(answer.IsAccepted, answer.Reason);
            Assert.Empty(answer.Refused);
            Assert.Equal(expected, machine.State("PJ-1"));
            Assert.Equal(from == expected ? ["PJ-2"] : ["PJ-1", "PJ-2"], answer.ProcessJobs);
        }
    }

    [Fact]
    public void A_control_job_is_over_when_the_last_process_job_that_was_running_is()
    {
        var machine = Build(["PJ-1", "PJ-2", "PJ-3"]);
        List<ControlJobStateChangedEventArgs> seen = [];

        machine.Put("PJ-1", ProcessJobState.Processing);
        machine.Put("PJ-2", ProcessJobState.Processing);
        machine.Controls.JobStateChanged += (_, args) => seen.Add(args);

        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Stop).IsAccepted);
        Assert.Equal((ControlJobState.Executing, ControlJobCompletion.Stopped), (machine.Job.State, machine.Job.Ending));

        Assert.True(machine.Processes.StopComplete("PJ-1").IsAccepted);
        Assert.Empty(seen);

        // However each of them ended, the lot was stopped.
        Assert.True(machine.Processes.Abort("PJ-2").IsAccepted);
        Assert.True(machine.Processes.AbortComplete("PJ-2").IsAccepted);
        Assert.Equal((ControlJobState.Completed, ControlJobCompletion.Stopped), (machine.Job.State, Assert.Single(seen).Completion));

        // Kept, because nobody said otherwise, and free for another control job.
        Assert.Equal(ProcessJobState.Queued, machine.State("PJ-3"));
        Assert.Null(machine.Bridge.Check("CJ-2", new ControlJobProperties { Processing = Listing("PJ-3") }));
    }

    [Theory]
    [InlineData(ControlJobState.Queued, ControlJobCommand.Cancel)]
    [InlineData(ControlJobState.Queued, ControlJobCommand.Stop)]
    [InlineData(ControlJobState.Queued, ControlJobCommand.Abort)]
    [InlineData(ControlJobState.Selected, ControlJobCommand.Stop)]
    [InlineData(ControlJobState.WaitingForStart, ControlJobCommand.Abort)]
    [InlineData(ControlJobState.Paused, ControlJobCommand.Stop)]
    public void Process_jobs_that_have_not_started_are_kept_or_removed_as_the_host_said(
        ControlJobState state,
        ControlJobCommand command)
    {
        foreach (var (said, unsaid, removed) in new (ControlJobAction?, ControlJobAction, bool)[]
        {
            (ControlJobAction.SaveJobs, ControlJobAction.RemoveJobs, false),
            (ControlJobAction.RemoveJobs, ControlJobAction.SaveJobs, true),
            (null, ControlJobAction.SaveJobs, false),
            (null, ControlJobAction.RemoveJobs, true),
        })
        {
            var machine = Build(["PJ-1", "PJ-2"], options: new ControlJobProcessOptions { ActionWhenUnsaid = unsaid }, state: state);
            var job = machine.Job;
            var answer = machine.Bridge.Command(Lot, command, said);

            Assert.True(answer.IsAccepted, answer.Reason);
            Assert.Equal(removed ? ["PJ-1", "PJ-2"] : [], answer.ProcessJobs);
            Assert.Equal(removed ? [] : ["PJ-1", "PJ-2"], machine.Processes.Queue);

            // Nothing was running, so there was nothing to wait for.
            Assert.Equal((true, said), (job.IsFinished, job.Action));
            Assert.Equal(state is ControlJobState.Queued, machine.Controls.Find(Lot) is null);
            Assert.Null(machine.Controls.Current);
        }
    }

    [Fact]
    public void A_command_the_control_job_refuses_reaches_nobody()
    {
        var machine = Build(["PJ-1", "PJ-2"]);

        machine.Put("PJ-1", ProcessJobState.Processing);

        var answer = machine.Bridge.Command(Lot, ControlJobCommand.Cancel, ControlJobAction.RemoveJobs);

        Assert.False(answer.IsAccepted);
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, answer.Error!.Code);
        Assert.Equal((ProcessJobState.Processing, ProcessJobState.Queued), (machine.State("PJ-1"), machine.State("PJ-2")));

        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, machine.Bridge.Command("CJ-404", ControlJobCommand.Stop).Error!.Code);
    }

    [Fact]
    public void A_pause_holds_back_the_ones_to_come_and_lets_the_running_ones_go_on()
    {
        var machine = Build(["PJ-1"]);

        machine.Put("PJ-1", ProcessJobState.Processing);

        var answer = machine.Bridge.Command(Lot, ControlJobCommand.Pause);

        Assert.True(answer.IsAccepted);
        Assert.Empty(answer.ProcessJobs);
        Assert.Equal(ProcessJobState.Processing, machine.State("PJ-1"));

        // Over while the lot was held: the lot is not over until it is let go on.
        Assert.True(machine.Processes.MaterialProcessed("PJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Paused, machine.Job.State);
        Assert.Contains(nameof(ControlJobState.Paused), machine.Bridge.Finish(Lot).Reason, StringComparison.Ordinal);

        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Resume).IsAccepted);
        Assert.Equal((ControlJobState.Completed, ControlJobCompletion.Completed), (machine.Job.State, machine.Job.Completion));
    }

    [Fact]
    public void A_process_job_taken_out_of_the_queue_is_not_waited_for()
    {
        var machine = Build(["PJ-1", "PJ-2"]);

        machine.Run("PJ-1");

        var waiting = machine.Bridge.Finish(Lot);

        Assert.False(waiting.IsAccepted);
        Assert.Equal(["PJ-2"], waiting.Refused.Keys);
        Assert.Contains(nameof(ProcessJobState.Queued), waiting.Refused["PJ-2"], StringComparison.Ordinal);

        // S16F17 from the host, and the lot is over: nothing else of it is left to run.
        Assert.True(machine.Processes.Dequeue("PJ-2").IsAccepted);
        Assert.Equal((ControlJobState.Completed, ControlJobCompletion.Completed), (machine.Job.State, machine.Job.Completion));
    }

    [Fact]
    public void Without_listening_it_is_asked_whether_that_was_the_last()
    {
        var machine = Build(["PJ-1", "PJ-2"], attach: false);

        machine.Run("PJ-1");
        Assert.True(machine.Processes.Dequeue("PJ-2").IsAccepted);
        Assert.Equal(ControlJobState.Executing, machine.Job.State);

        var next = machine.Bridge.BeginNext(Lot);

        Assert.True(next.IsAccepted);
        Assert.Empty(next.ProcessJobs);
        Assert.Equal(ControlJobState.Completed, machine.Job.State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_control_job_is_not_done_before_any_of_its_process_jobs_is(bool attach)
    {
        var machine = Build(["PJ-1"], attach: attach);

        // As it looks where a host creates the control job first.
        Assert.True(machine.Processes.Dequeue("PJ-1").IsAccepted);

        // One that belongs to nobody is no news of it.
        machine.Create("PJ-9");
        machine.Run("PJ-9");
        Assert.Equal(ControlJobState.Executing, machine.Job.State);

        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Pause).IsAccepted);
        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Resume).IsAccepted);
        Assert.Contains("has ended", machine.Bridge.Finish(Lot).Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Executing, machine.Job.State);

        machine.Create("PJ-1");
        machine.Run("PJ-1");
        Assert.Equal(attach ? ControlJobState.Completed : ControlJobState.Executing, machine.Job.State);

        // Detached it is over only when the application says so.
        Assert.True(attach || machine.Bridge.Command(Lot, ControlJobCommand.Pause).IsAccepted);
        Assert.True(attach || machine.Bridge.Command(Lot, ControlJobCommand.Resume).IsAccepted);
        Assert.Equal(attach ? ControlJobState.Completed : ControlJobState.Executing, machine.Job.State);
        Assert.Equal(!attach, machine.Bridge.Finish(Lot).IsAccepted);
    }

    [Fact]
    public void A_control_job_without_its_process_jobs_can_still_be_stopped()
    {
        var machine = Build(["PJ-1"]);

        Assert.True(machine.Processes.Dequeue("PJ-1").IsAccepted);
        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Stop).IsAccepted);
        Assert.Equal(ControlJobCompletion.Stopped, machine.Job.Completion);
    }

    [Fact]
    public void Process_jobs_that_ended_and_were_removed_still_count()
    {
        var machine = Build(["PJ-1"]);

        Assert.True(machine.Processes.BeginSetup("PJ-1").IsAccepted);
        Assert.True(machine.Processes.SetupComplete("PJ-1").IsAccepted);
        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Pause).IsAccepted);
        Assert.True(machine.Processes.MaterialProcessed("PJ-1").IsAccepted);
        Assert.True(machine.Processes.Remove("PJ-1").IsAccepted);

        Assert.True(machine.Bridge.Command(Lot, ControlJobCommand.Resume).IsAccepted);
        Assert.Equal(ControlJobCompletion.Completed, machine.Job.Completion);
    }

    [Fact]
    public void Finishing_says_what_it_could_not_do()
    {
        var machine = Build(["PJ-1"]);

        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, machine.Bridge.Finish("CJ-404").Error!.Code);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, machine.Bridge.BeginNext("CJ-404").Error!.Code);

        Assert.True(machine.Controls.Create("CJ-2", ["CAR-001"]).IsAccepted);
        Assert.Contains("lists no process job", machine.Bridge.Finish("CJ-2").Reason, StringComparison.Ordinal);
        Assert.Equal(ControlJobState.Queued, machine.Controls.Find("CJ-2")!.State);
    }

    [Fact]
    public void A_process_job_that_moves_on_before_its_turn_is_told_as_what_it_is_then()
    {
        var machine = Build(["PJ-1", "PJ-2"]);

        machine.Put("PJ-1", ProcessJobState.SettingUp);
        machine.Put("PJ-2", ProcessJobState.SettingUp);

        // PJ-2 is taken to be paused between the stop of PJ-1 and its own turn.
        machine.Processes.JobStateChanged += (_, args) =>
        {
            if (args.Job.ProcessJobId == "PJ-1" && args.Current is ProcessJobState.Stopping)
            {
                Assert.True(machine.Processes.Pause("PJ-2").IsAccepted);
            }
        };

        var answer = machine.Bridge.Command(Lot, ControlJobCommand.Stop);

        Assert.Equal(["PJ-1", "PJ-2"], answer.ProcessJobs);
        Assert.Equal(ProcessJobState.Stopping, machine.State("PJ-2"));
        Assert.True(machine.Processes.StopComplete("PJ-1").IsAccepted);
        Assert.Equal(ControlJobState.Executing, machine.Job.State);
        Assert.True(machine.Processes.StopComplete("PJ-2").IsAccepted);
        Assert.Equal(ControlJobState.Completed, machine.Job.State);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_process_job_that_moves_on_while_it_is_told_is_told_again()
    {
        var token = TestContext.Current.CancellationToken;
        string[] ids = [.. Enumerable.Range(0, 300).Select(static number => $"PJ-{number}")];

        // Two threads go down the same list, one finishing the setup of what the other is about to end. The
        // end of each lets the first go for the next one, so that now and then a process job starts between
        // being looked at and being told.
        for (var round = 0; round < 40; round++)
        {
            var machine = Build(ids);
            var turn = 0;
            var isOver = false;

            foreach (var id in ids)
            {
                machine.Put(id, ProcessJobState.SettingUp);
            }

            machine.Processes.JobStateChanged += (_, args) =>
            {
                if (args.Current is ProcessJobState.Stopping or ProcessJobState.ProcessComplete)
                {
                    Interlocked.Increment(ref turn);
                }
            };

            var starting = Task.Run(
                () =>
                {
                    for (var index = 0; index < ids.Length; index++)
                    {
                        while (Volatile.Read(ref turn) < index && !Volatile.Read(ref isOver))
                        {
                        }

                        // A little later each time, to come between the look and the telling.
                        Thread.SpinWait(index % 24);
                        machine.Processes.SetupComplete(ids[index]);
                    }
                },
                token);

            var answer = await Task.Run(() => machine.Bridge.Command(Lot, ControlJobCommand.Stop), token);

            Volatile.Write(ref isOver, true);
            await starting;

            Assert.Empty(answer.Refused);
            Assert.Equal(ids, answer.ProcessJobs);
            Assert.All(ids, id => Assert.True(machine.State(id) is ProcessJobState.Stopping or ProcessJobState.ProcessComplete));
        }
    }

    [Fact]
    public void A_stop_waits_for_the_process_job_that_is_being_begun()
    {
        var patience = TimeSpan.FromSeconds(10);
        using var asked = new ManualResetEventSlim();
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var isOver = false;

        var machine = Build(["PJ-1"], options: new ControlJobProcessOptions
        {
            MaterialIsReady = _ =>
            {
                asked.Set();
                isOver = held.Wait(patience);
                return true;
            },
        });

        // Something else keeps the process jobs' lock, so the beginning stops halfway.
        machine.Create("PJ-9");
        machine.Processes.JobStateChanged += (_, args) =>
        {
            if (args.Job.ProcessJobId == "PJ-9")
            {
                held.Set();
                release.Wait(patience);
            }
        };

        var holding = new Thread(() =>
        {
            asked.Wait(patience);
            machine.Processes.BeginSetup("PJ-9");
        });
        var beginning = new Thread(() => machine.Bridge.BeginNext(Lot));
        var stopping = new Thread(() => machine.Bridge.Command(Lot, ControlJobCommand.Stop));

        bool IsBlocked(Thread thread)
            => SpinWait.SpinUntil(() => thread.ThreadState.HasFlag(ThreadState.WaitSleepJoin), patience);

        holding.Start();
        beginning.Start();

        try
        {
            Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref isOver), patience) && IsBlocked(beginning));
            stopping.Start();
            Assert.True(IsBlocked(stopping));

            // Were it let through now, it could have been down the list before PJ-1 began.
            Assert.Null(machine.Job.Ending);
        }
        finally
        {
            release.Set();
            Assert.True(holding.Join(patience) && beginning.Join(patience));
            Assert.True(stopping.ThreadState.HasFlag(ThreadState.Unstarted) || stopping.Join(patience));
        }

        Assert.Equal(ProcessJobState.Stopping, machine.State("PJ-1"));
        Assert.True(machine.Processes.StopComplete("PJ-1").IsAccepted);
        Assert.Equal(ControlJobCompletion.Stopped, machine.Job.Completion);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_stop_and_a_start_from_two_threads_leave_nothing_running()
    {
        var token = TestContext.Current.CancellationToken;

        for (var round = 0; round < 200; round++)
        {
            var machine = Build(["PJ-1", "PJ-2", "PJ-3"]);
            using var together = new Barrier(3);

            await Task.WhenAll(
                Task.Run(
                    () =>
                    {
                        together.SignalAndWait(token);

                        while (machine.Bridge.BeginNext(Lot) is { IsAccepted: true, ProcessJobs.Count: > 0 })
                        {
                        }
                    },
                    token),
                Task.Run(
                    () =>
                    {
                        together.SignalAndWait(token);

                        foreach (var id in new[] { "PJ-1", "PJ-2", "PJ-3" })
                        {
                            machine.Processes.SetupComplete(id);
                            machine.Processes.MaterialProcessed(id);
                        }
                    },
                    token),
                Task.Run(
                    () =>
                    {
                        together.SignalAndWait(token);
                        machine.Bridge.Command(Lot, ControlJobCommand.Stop);
                    },
                    token));

            foreach (var id in new[] { "PJ-1", "PJ-2", "PJ-3" })
            {
                machine.Processes.StopComplete(id);
                Assert.True(machine.State(id) is ProcessJobState.Queued or ProcessJobState.ProcessComplete, $"{id} is {machine.State(id)}");
            }

            Assert.Equal(ControlJobState.Completed, machine.Job.State);
        }
    }

    // -------------------------------------------------------------- what may be listed

    [Fact]
    public void A_control_job_lists_process_jobs_that_are_there_queued_and_nobody_elses()
    {
        var machine = Build(["PJ-1"]);

        machine.Create("PJ-2", "PJ-3");
        machine.Put("PJ-3", ProcessJobState.SettingUp);
        machine.Controls.CheckProperties = machine.Bridge.Check;

        ServiceError? Create(params string[] ids)
            => machine.Controls.Create("CJ-2", new ControlJobProperties { Processing = Listing(ids) }).Error;

        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, Create("PJ-2", "PJ-404")!.Code);
        Assert.Contains("twice", Create("PJ-2", "PJ-2")!.Text, StringComparison.Ordinal);
        Assert.Contains(nameof(ProcessJobState.SettingUp), Create("PJ-3")!.Text, StringComparison.Ordinal);
        Assert.Contains("'CJ-1'", Create("PJ-1")!.Text, StringComparison.Ordinal);
        Assert.Null(machine.Controls.Find("CJ-2"));

        Assert.Null(Create("PJ-2"));

        // Its own process job is not in somebody else's, and saying nothing of them is no fault.
        Assert.True(machine.Controls.Describe("CJ-2", new ControlJobProperties { Processing = Listing("PJ-2") }).IsAccepted);
        Assert.True(machine.Controls.Describe("CJ-2", new ControlJobProperties { DataCollectionPlan = "PLAN" }).IsAccepted);
        Assert.False(machine.Controls.Describe("CJ-2", new ControlJobProperties { Processing = Listing("PJ-1") }).IsAccepted);
    }

    // --------------------------------------------------------------------- attaching

    [Fact]
    public void Attached_it_ends_control_jobs_and_detached_it_leaves_them_to_the_application()
    {
        var machine = Build(["PJ-1", "PJ-2"], attach: false);

        Assert.False(machine.Bridge.IsAttached);
        Assert.False(machine.Controls.EndsWithItsProcessJobs);

        machine.Bridge.Attach();
        machine.Bridge.Attach();
        Assert.True(machine.Bridge.IsAttached);
        Assert.True(machine.Controls.EndsWithItsProcessJobs);

        machine.Bridge.Detach();
        machine.Bridge.Detach();
        Assert.False(machine.Bridge.IsAttached);
        Assert.False(machine.Controls.EndsWithItsProcessJobs);

        machine.Run("PJ-1");
        machine.Run("PJ-2");
        Assert.Equal(ControlJobState.Executing, machine.Job.State);
        Assert.True(machine.Bridge.Finish(Lot).IsAccepted);
        Assert.Equal(ControlJobCompletion.Completed, machine.Job.Completion);
    }

    [Fact]
    public void Null_arguments_are_rejected()
    {
        var processes = new ProcessJobManager();
        var controls = new ControlJobManager();
        var bridge = new ControlJobProcessBridge(processes, controls);

        Assert.Equal(ControlJobAction.SaveJobs, bridge.Options.ActionWhenUnsaid);
        Assert.Null(bridge.Options.MaterialIsReady);
        Assert.Throws<ArgumentNullException>(() => new ControlJobProcessBridge(null!, controls));
        Assert.Throws<ArgumentNullException>(() => new ControlJobProcessBridge(processes, null!));
        Assert.Throws<ArgumentNullException>(() => bridge.BeginNext(null!));
        Assert.Throws<ArgumentNullException>(() => bridge.Finish(null!));
        Assert.Throws<ArgumentNullException>(() => bridge.Command(null!, ControlJobCommand.Stop));
        Assert.Throws<ArgumentNullException>(() => bridge.Check(null!, new ControlJobProperties()));
        Assert.Throws<ArgumentNullException>(() => bridge.Check(Lot, null!));
    }
}
