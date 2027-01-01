// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.Validation;

/// <summary>Everything that can be wrong with a project or with a change to one.</summary>
/// <remarks>
/// A code is kept for good, because translations, documents and agents go by it. SGS0 is for a change that
/// was refused, SGS1 for hosts, machines and links, SGS2 for scenarios, SGS4 for what a machine has.
/// SGS3 is for a run: why it did not begin, or why it failed. SGS5 is for customers, and SGS6 for what the factory
/// makes and how it is kept busy.
/// </remarks>
public static class IssueKinds
{
    /// <summary>The project moved on since whoever asks last looked at it.</summary>
    public static IssueKind Stale { get; } = new("SGS0001", IssueSeverity.Error, "The project is at revision {current} and the change was made for {expected}.");

    /// <summary>There is one with this identifier.</summary>
    public static IssueKind Exists { get; } = new("SGS0002", IssueSeverity.Error, "There is a {what} already.");

    /// <summary>There is none with this identifier.</summary>
    public static IssueKind NotFound { get; } = new("SGS0003", IssueSeverity.Error, "There is no {what}.");

    /// <summary>A name that cannot be shown.</summary>
    public static IssueKind BadName { get; } = new("SGS0004", IssueSeverity.Error, "'{name}' is not a name: 1 to 120 letters in one line.");

    /// <summary>Two ports of different kinds.</summary>
    public static IssueKind KindsDiffer { get; } = new("SGS0005", IssueSeverity.Error, "{from} does not go into {to}.");

    /// <summary>A port that takes one edge and has it.</summary>
    public static IssueKind PortTaken { get; } = new("SGS0006", IssueSeverity.Error, "The port is taken by {edge}.");

    /// <summary>A port that the node does not have.</summary>
    public static IssueKind NoSuchPort { get; } = new("SGS0007", IssueSeverity.Error, "A node of type {type} has no {direction} '{port}'.");

    /// <summary>A node and itself.</summary>
    public static IssueKind JoinedToItself { get; } = new("SGS0008", IssueSeverity.Error, "A node is not joined to itself.");

    /// <summary>A value that would have to be known to find itself.</summary>
    public static IssueKind GoesInACircle { get; } = new("SGS0009", IssueSeverity.Error, "The value would have to be known to find itself.");

    /// <summary>A kind of node that this Studio does not have.</summary>
    public static IssueKind CannotMake { get; } = new("SGS0010", IssueSeverity.Error, "There is no type of node '{type}'.");

    /// <summary>A node that would become another kind of node.</summary>
    public static IssueKind TypeChanged { get; } = new("SGS0011", IssueSeverity.Error, "The type of a node stays what it is. Remove the node and add another.");

    /// <summary>Nothing to take back, or to do again.</summary>
    public static IssueKind NothingLeft { get; } = new("SGS0012", IssueSeverity.Error, "There is nothing to {what}.");

    /// <summary>No project is open.</summary>
    public static IssueKind NoProject { get; } = new("SGS0013", IssueSeverity.Error, "No project is open.");

    /// <summary>Something that nothing could name.</summary>
    public static IssueKind NoIdentifier { get; } = new("SGS0014", IssueSeverity.Error, "A {what} needs an identifier: {rule}");

    /// <summary>Two variables of a scenario with one name.</summary>
    public static IssueKind SameVariable { get; } = new("SGS0015", IssueSeverity.Error, "Two variables have the name '{name}'.");

    /// <summary>A change that would give two things of a machine the same number for a customer.</summary>
    /// <remarks>It keeps the change from being made: nobody could say afterwards which of the two somebody means.</remarks>
    public static IssueKind NumberTaken { get; } = new("SGS0016", IssueSeverity.Error, "{customer} would have one number or name for two things of {machine}.");

    /// <summary>A machine at the ends of more than one link.</summary>
    public static IssueKind ManyLinks { get; } = new("SGS1001", IssueSeverity.Error, "{endpoint} has {count} links. HSMS-SS allows a machine one.");

    /// <summary>Two ends that do not mean the same device.</summary>
    public static IssueKind DeviceIdsDiffer { get; } = new("SGS1002", IssueSeverity.Warning, "The host has device id {host} and the machine {equipment}, so messages are answered with S9F1.");

    /// <summary>Two ends that both wait, or both connect.</summary>
    public static IssueKind SameMode { get; } = new("SGS1003", IssueSeverity.Error, "Both ends are {mode}, so they never meet.");

    /// <summary>An end with nobody at it, or with the wrong one.</summary>
    public static IssueKind BadEnd { get; } = new("SGS1004", IssueSeverity.Error, "The {role} end is at '{endpoint}', which is not a {role} of this project.");

    /// <summary>Times that cannot go together.</summary>
    public static IssueKind BadTimer { get; } = new("SGS1005", IssueSeverity.Error, "{timer} is {value} s and has to be {rule}.");

    /// <summary>An address that is none.</summary>
    public static IssueKind BadAddress { get; } = new("SGS1006", IssueSeverity.Error, "'{address}' port {port} is not an IP address and a port from 1 to 65535.");

    /// <summary>A real system on a cable that is not there.</summary>
    public static IssueKind ExternalInMemory { get; } = new("SGS1007", IssueSeverity.Error, "{endpoint} is outside Studio, and a cable in memory does not lead there. It needs TCP.");

    /// <summary>Two real systems, and nothing for Studio to do.</summary>
    public static IssueKind BothExternal { get; } = new("SGS1008", IssueSeverity.Error, "Both ends are outside Studio, so there is nothing to simulate.");

    /// <summary>A device id that does not go into its fifteen bits.</summary>
    public static IssueKind BadDeviceId { get; } = new("SGS1009", IssueSeverity.Error, "Device id {value} is more than 32767, which is the most that fits.");

    /// <summary>A delay that is none, or on a cable that Studio cannot make slow.</summary>
    public static IssueKind BadDelay { get; } = new("SGS1010", IssueSeverity.Error, "A delay of {value} s cannot be: it is zero or more, and only on a cable in memory.");

    /// <summary>A number or a name that the machine does not have.</summary>
    public static IssueKind NotDefined { get; } = new("SGS2001", IssueSeverity.Error, "{endpoint} has no {what} {id}.");

    /// <summary>A message that is not built as the catalogue has it.</summary>
    public static IssueKind DiffersFromCatalogue { get; } = new("SGS2002", IssueSeverity.Warning, "{message} is not as the catalogue has it: {difference}");

    /// <summary>A wait that somebody forgot can be in vain.</summary>
    public static IssueKind NoTimeout { get; } = new("SGS2003", IssueSeverity.Warning, "Nothing happens when the time is up: the port 'timeout' leads nowhere.");

    /// <summary>A kind of node that this Studio does not know.</summary>
    public static IssueKind UnknownType { get; } = new("SGS2004", IssueSeverity.Error, "This Studio does not know nodes of type '{type}' version {version}.");

    /// <summary>A node that does not say which machine.</summary>
    public static IssueKind NoEndpoint { get; } = new("SGS2005", IssueSeverity.Error, "The node does not say which machine it is about.");

    /// <summary>A field that is empty and may not be.</summary>
    public static IssueKind MissingParameter { get; } = new("SGS2006", IssueSeverity.Error, "'{parameter}' is empty.");

    /// <summary>A field with something in it that does not belong there.</summary>
    public static IssueKind BadParameter { get; } = new("SGS2007", IssueSeverity.Error, "'{parameter}' cannot be {value}: it takes {expected}.");

    /// <summary>An edge that joins nothing.</summary>
    public static IssueKind BadEdge { get; } = new("SGS2008", IssueSeverity.Error, "The edge {edge} does not hold. {reason}");

    /// <summary>A step that nothing leads to.</summary>
    public static IssueKind Unreachable { get; } = new("SGS2009", IssueSeverity.Warning, "Nothing leads to this step, so it never runs.");

    /// <summary>A scenario that runs itself.</summary>
    public static IssueKind RunsItself { get; } = new("SGS2010", IssueSeverity.Error, "The scenario runs itself: {way}.");

    /// <summary>A name that is not among the variables of the scenario.</summary>
    public static IssueKind NoSuchVariable { get; } = new("SGS2011", IssueSeverity.Error, "The scenario has no variable '{name}'.");

    /// <summary>An input that has to have a value and has none.</summary>
    public static IssueKind MissingInput { get; } = new("SGS2012", IssueSeverity.Error, "Nothing is joined to '{port}'.");

    /// <summary>A scenario or a template that is not in the project.</summary>
    public static IssueKind NotInProject { get; } = new("SGS2013", IssueSeverity.Error, "The project has no {what} '{id}'.");

    /// <summary>A text that is no message.</summary>
    public static IssueKind BadSml { get; } = new("SGS2014", IssueSeverity.Error, "This is no message in SML: {error}");

    /// <summary>A step that somebody would have to do whom Studio cannot tell to.</summary>
    public static IssueKind NotOurs { get; } = new("SGS2015", IssueSeverity.Error, "This is something that {endpoint} does by itself, because it is outside Studio. Pass the step over, or remove it.");

    /// <summary>A clock that a real system does not go by.</summary>
    public static IssueKind SpeedWithTcp { get; } = new("SGS3001", IssueSeverity.Error, "A speed of {speed} does not go with a TCP link: the clock at the other end is a real one.");

    /// <summary>A link to a real system that nobody allowed.</summary>
    public static IssueKind OutsideNotAllowed { get; } = new("SGS3002", IssueSeverity.Error, "The link leads out of Studio, and nobody allowed that.");

    /// <summary>A scenario that says of itself that it failed.</summary>
    public static IssueKind Failed { get; } = new("SGS3003", IssueSeverity.Error, "{reason}");

    /// <summary>Two values that should compare otherwise.</summary>
    public static IssueKind NotAsExpected { get; } = new("SGS3004", IssueSeverity.Error, "It should be {left} {operator} {right}, and it is not.");

    /// <summary>A way that nobody thought of.</summary>
    public static IssueKind LeadsNowhere { get; } = new("SGS3005", IssueSeverity.Error, "It went on at '{port}', and nothing is joined there.");

    /// <summary>A value that is not there yet.</summary>
    public static IssueKind NoValue { get; } = new("SGS3006", IssueSeverity.Error, "'{port}' has no value. The step it comes from has not run, or had none.");

    /// <summary>A value that turned out to be of the wrong kind.</summary>
    public static IssueKind BadValue { get; } = new("SGS3007", IssueSeverity.Error, "'{parameter}' became {value} in this run, and it takes {expected}.");

    /// <summary>A message with nothing to go over.</summary>
    public static IssueKind LinkDown { get; } = new("SGS3008", IssueSeverity.Error, "The link to {endpoint} is not up: {error}");

    /// <summary>Something that Studio did not see coming.</summary>
    public static IssueKind Unexpected { get; } = new("SGS3009", IssueSeverity.Error, "{error}");

    /// <summary>A scenario while another is running.</summary>
    public static IssueKind StillRunning { get; } = new("SGS3010", IssueSeverity.Error, "A scenario is running. Stop it first.");

    /// <summary>A scenario that would go on for ever in no time.</summary>
    public static IssueKind NeverWaits { get; } = new("SGS3011", IssueSeverity.Error, "It took {count} steps and never waited for anything, so it would go on for ever.");

    /// <summary>An answer that comes too late, or to something that was no question.</summary>
    public static IssueKind CannotAnswer { get; } = new("SGS3012", IssueSeverity.Error, "{message} cannot be answered: {reason}.");

    /// <summary>An event or an alarm of which the host hears nothing.</summary>
    public static IssueKind NotReported { get; } = new("SGS3013", IssueSeverity.Warning, "The {what} {id} is not reported to the host: {reason}.");

    /// <summary>An answer that is no SECS-II.</summary>
    public static IssueKind Unreadable { get; } = new("SGS3014", IssueSeverity.Warning, "The answer cannot be read: {error}");

    /// <summary>Nobody at the other end of a TCP link, or nobody who speaks HSMS.</summary>
    public static IssueKind NoConnection { get; } = new("SGS3015", IssueSeverity.Warning, "There was no connection over {address} port {port}: {error}");

    /// <summary>Something is to be done in a run, and there is none.</summary>
    public static IssueKind NothingRuns { get; } = new("SGS3016", IssueSeverity.Error, "No scenario is running, so there is nothing that this could be done in.");

    /// <summary>A line without anything to do.</summary>
    public static IssueKind NothingToMake { get; } = new("SGS3017", IssueSeverity.Error, "The project makes nothing yet: no product has a route.");

    /// <summary>A machine that is out of the line.</summary>
    public static IssueKind MachineDown { get; } = new("SGS3018", IssueSeverity.Warning, "{machine} could not be made ready and takes no lots.");

    /// <summary>Lots that did not come through.</summary>
    public static IssueKind LotsLeft { get; } = new("SGS3019", IssueSeverity.Error, "Lots that did not come through: {count}. The first of them is {lot}, because of {code}.");

    /// <summary>Two of the same number or name.</summary>
    public static IssueKind DefinedTwice { get; } = new("SGS4001", IssueSeverity.Error, "The machine has {what} {id} more than once.");

    /// <summary>A report or an event with a number in it that is none.</summary>
    public static IssueKind PartNotDefined { get; } = new("SGS4002", IssueSeverity.Error, "{where} names {what} {id}, which the machine does not have.");

    /// <summary>A value that would arrive as another.</summary>
    public static IssueKind DoesNotFit { get; } = new("SGS4003", IssueSeverity.Error, "{what} {id} is {format}, and {value} does not go into that.");

    /// <summary>The alarm that means all alarms.</summary>
    public static IssueKind AlarmZero { get; } = new("SGS4004", IssueSeverity.Error, "Alarm 0 stands for all alarms in S5F3, so none may have that number.");

    /// <summary>Something is different for a customer that is not there for anybody.</summary>
    /// <remarks>No more than a warning: it does nothing, and the scenarios of that customer still run.</remarks>
    public static IssueKind LostOverride { get; } = new("SGS5001", IssueSeverity.Warning, "Something is different for {customer} about {what} {id}, which the project does not have.");

    /// <summary>A step that nobody can do.</summary>
    public static IssueKind NoMachine { get; } = new("SGS6001", IssueSeverity.Error, "No machine does the step '{step}', so no lot comes past it.");

    /// <summary>A product that no lot is ever made of.</summary>
    public static IssueKind NoRoute { get; } = new("SGS6002", IssueSeverity.Warning, "{product} has no steps, so no lot of it is made.");

    /// <summary>A code that cannot be printed, or that all lots would have.</summary>
    public static IssueKind BadCode { get; } = new("SGS6003", IssueSeverity.Error, "'{code}' cannot be a code: {rule}");

    /// <summary>A number of a product, a step or the plan that is too small or too large.</summary>
    public static IssueKind OutOfRange { get; } = new("SGS6004", IssueSeverity.Error, "'{parameter}' is {value}, and it goes from {least} to {most}.");

    /// <summary>Something that a lot has, where there is none.</summary>
    public static IssueKind NoLot { get; } = new("SGS6005", IssueSeverity.Error, "There is no lot here, so '{name}' stands for nothing.");

    /// <summary>Something in braces that looks like a part of a lot, and is none.</summary>
    public static IssueKind NoSuchBlank { get; } = new("SGS6006", IssueSeverity.Error, "A lot has nothing with the name '{name}'.");

    /// <summary>A node that is about one machine of several that the route brings to its scenario.</summary>
    public static IssueKind ForOneAlone { get; } = new("SGS6007", IssueSeverity.Warning, "This is about {machine} whichever machine has the lot, and the route brings {count} of them here.");

    /// <summary>Gets all of them.</summary>
    public static ValueList<IssueKind> All { get; } =
    [
        Stale, Exists, NotFound, BadName, KindsDiffer, PortTaken, NoSuchPort, JoinedToItself, GoesInACircle, CannotMake, TypeChanged,
        NothingLeft, NoProject, NoIdentifier, SameVariable, NumberTaken,
        ManyLinks, DeviceIdsDiffer, SameMode, BadEnd, BadTimer, BadAddress, ExternalInMemory, BothExternal, BadDeviceId, BadDelay,
        NotDefined, NoTimeout, UnknownType, NoEndpoint, MissingParameter, BadParameter, BadEdge, Unreachable, RunsItself, NoSuchVariable,
        MissingInput, NotInProject, DiffersFromCatalogue, BadSml, NotOurs,
        SpeedWithTcp, OutsideNotAllowed, Failed, NotAsExpected, LeadsNowhere, NoValue, BadValue, LinkDown, Unexpected, StillRunning,
        NeverWaits, CannotAnswer, NotReported, Unreadable, NoConnection, NothingRuns, NothingToMake, MachineDown, LotsLeft,
        DefinedTwice, PartNotDefined, DoesNotFit, AlarmZero,
        LostOverride,
        NoMachine, NoRoute, BadCode, OutOfRange, NoLot, NoSuchBlank, ForOneAlone,
    ];
}
