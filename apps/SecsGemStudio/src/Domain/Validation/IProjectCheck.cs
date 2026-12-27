// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Domain.Validation;

/// <summary>Finds what is wrong with a project where it takes more than the project to see it.</summary>
/// <remarks>
/// The domain knows nothing of SML or of the catalogue of messages, so whoever does adds one of these. It is
/// asked after each edit, by several threads at a time, and has to be quick.
/// </remarks>
public interface IProjectCheck
{
    /// <summary>Looks at a project.</summary>
    /// <param name="project">The project.</param>
    /// <returns>What is wrong with it.</returns>
    IEnumerable<Issue> Check(SimulationProject project);
}
