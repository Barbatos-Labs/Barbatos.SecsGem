// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes;

/// <summary>How a service of stream 15 went - <c>RMACK</c>.</summary>
/// <remarks>
/// A code with no name here is as it came. Only <see cref="Successful"/> says that all of it was done.
/// </remarks>
public enum RecipeAcknowledgement : byte
{
    /// <summary>It was done.</summary>
    Successful = 0,

    /// <summary>It was not done.</summary>
    CannotPerform = 1,

    /// <summary>It was done, and something was wrong.</summary>
    PerformedWithErrors = 2,

    /// <summary>It will be done, and a message will say when - S6F25 or S15F53.</summary>
    WillBePerformed = 3,

    /// <summary>There is no request that this belongs to.</summary>
    NoSuchRequest = 4,
}

/// <summary>Whether a long message may be sent - <c>RMGRNT</c>.</summary>
public enum RecipeGrant : byte
{
    /// <summary>Send it.</summary>
    Granted = 0,

    /// <summary>Not now. Ask again.</summary>
    NotNow = 1,

    /// <summary>There is no room for it.</summary>
    NoSpace = 2,

    /// <summary>The request is waiting for somebody.</summary>
    OnHold = 3,
}

/// <summary>What is to be done with a recipe namespace - <c>RMNSCMD</c>.</summary>
public enum RecipeNamespaceCommand : byte
{
    /// <summary>Make one.</summary>
    Create = 1,

    /// <summary>Delete it.</summary>
    Delete = 5,
}

/// <summary>Whether a recipe is there, and whether it can be changed - <c>RCPSTAT</c>.</summary>
public enum RecipeStatus : byte
{
    /// <summary>There is no such recipe.</summary>
    DoesNotExist = 0,

    /// <summary>It is there and can be changed.</summary>
    Unprotected = 8,

    /// <summary>It is there and cannot be changed.</summary>
    Protected = 9,
}

/// <summary>What is to be done with managed recipes - <c>RCPCMD</c>.</summary>
public enum RecipeCommand : byte
{
    /// <summary>Delete them.</summary>
    Delete = 5,

    /// <summary>Let them be changed again.</summary>
    Unprotect = 8,

    /// <summary>Let nobody change them.</summary>
    Protect = 9,

    /// <summary>Check them.</summary>
    Verify = 10,

    /// <summary>Tie each to the recipes it calls.</summary>
    Link = 11,

    /// <summary>Undo that.</summary>
    Unlink = 12,

    /// <summary>Approve them for use.</summary>
    Certify = 13,

    /// <summary>Undo that.</summary>
    Decertify = 14,

    /// <summary>Send them to the agent.</summary>
    Download = 15,

    /// <summary>Fetch them from the agent.</summary>
    Upload = 16,
}

/// <summary>Which parts of a managed recipe a message is about - <c>RCPSECCODE</c>.</summary>
/// <remarks>These six are all there are. The numbers add up, and not every sum has a meaning.</remarks>
public enum RecipeSectionCode : byte
{
    /// <summary>The generic attributes.</summary>
    Generic = 1,

    /// <summary>The generic attributes and the body.</summary>
    GenericAndBody = 3,

    /// <summary>The data sets of every agent.</summary>
    EveryAgent = 4,

    /// <summary>The generic attributes, the body and the data sets of every agent.</summary>
    All = 7,

    /// <summary>The data set of one agent.</summary>
    OneAgent = 8,

    /// <summary>The generic attributes, the body and the data set of one agent.</summary>
    GenericBodyAndOneAgent = 11,
}

/// <summary>What is to be done with the recipes a machine has - <c>RCPDEL</c>.</summary>
public enum RecipeRemoval : byte
{
    /// <summary>Delete them.</summary>
    Delete = 0,

    /// <summary>Keep them, and stop using them.</summary>
    Deselect = 1,
}

/// <summary>What has happened to a recipe - <c>RMCHGSTAT</c>.</summary>
/// <remarks>A code with no name here is as it came.</remarks>
public enum RecipeChange : uint
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>It was made.</summary>
    Created = 1,

    /// <summary>It was changed.</summary>
    Updated = 2,

    /// <summary>It was stored, and is new.</summary>
    Stored = 3,

    /// <summary>It took the place of another.</summary>
    Replaced = 4,

    /// <summary>It was deleted.</summary>
    Deleted = 5,

    /// <summary>It is a copy, and is new.</summary>
    Copied = 6,

    /// <summary>It has another name.</summary>
    Renamed = 7,

    /// <summary>It can be changed again.</summary>
    Unprotected = 8,

    /// <summary>It can no longer be changed.</summary>
    Protected = 9,

    /// <summary>It was checked.</summary>
    Verified = 10,

    /// <summary>It was tied to the recipes it calls.</summary>
    Linked = 11,

    /// <summary>That was undone.</summary>
    Unlinked = 12,

    /// <summary>It was approved for use.</summary>
    Certified = 13,

    /// <summary>That was undone.</summary>
    Decertified = 14,

    /// <summary>It was selected.</summary>
    Selected = 15,

    /// <summary>It is no longer selected.</summary>
    Deselected = 16,
}

/// <summary>What a machine says to a large recipe - <c>ACKC15</c>.</summary>
/// <remarks>A code with no name here is as it came, and is not a yes.</remarks>
public enum LargeRecipeAcknowledgement : byte
{
    /// <summary>It was done.</summary>
    Accepted = 0,

    /// <summary>It will be done, and a message will say when.</summary>
    WillBePerformed = 1,

    /// <summary>There is no data set of that name.</summary>
    NotFound = 2,

    /// <summary>It is not allowed.</summary>
    PermissionNotGranted = 3,

    /// <summary>It failed, and there is no code for why.</summary>
    Unspecified = 4,
}
