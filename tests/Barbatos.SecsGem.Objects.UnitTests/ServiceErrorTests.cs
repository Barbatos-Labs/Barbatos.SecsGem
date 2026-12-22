// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Reflection;
using Barbatos.SecsGem.Catalog;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>What is wrong, and the codes for it.</summary>
public class ServiceErrorTests
{
    [Fact]
    public void Every_code_the_item_prints_has_a_name_up_to_the_clients_it_does_not_serve()
    {
        Assert.True(SecsCatalog.TryGetDataItem("ERRCODE", out var item));

        var printed = item!.Codes
            .Select(code => code.Value)
            .Where(value => !value.Contains('-', StringComparison.Ordinal))
            .Select(value => uint.Parse(value, CultureInfo.InvariantCulture))
            .Where(value => value <= ServiceErrorCodes.InvalidCommand);

        var named = Codes().Where(code => code is not (ServiceErrorCodes.FirstUserDefined or ServiceErrorCodes.LastUserDefined));

        Assert.Equal(printed, named.Order());
        Assert.Contains(item.Codes, code => code.Value == $"{ServiceErrorCodes.FirstUserDefined}-{ServiceErrorCodes.LastUserDefined}");
    }

    /// <summary>The words beside the numbers, one for each name, so that no two have changed places.</summary>
    [Theory]
    [InlineData(ServiceErrorCodes.None, "No error")]
    [InlineData(ServiceErrorCodes.UnknownObjectInSpecifier, "Unknown object in Object Specifier")]
    [InlineData(ServiceErrorCodes.UnknownObjectInstance, "Unknown object instance")]
    [InlineData(ServiceErrorCodes.InvalidAttributeValue, "Invalid attribute value")]
    [InlineData(ServiceErrorCodes.SyntaxError, "Syntax error")]
    [InlineData(ServiceErrorCodes.ObjectIdentifierInUse, "Object identifier in use")]
    [InlineData(ServiceErrorCodes.ParametersImproperlySpecified, "Parameters improperly specified")]
    [InlineData(ServiceErrorCodes.InsufficientParameters, "Insufficient parameters specified")]
    [InlineData(ServiceErrorCodes.UnsupportedOption, "Unsupported option requested")]
    [InlineData(ServiceErrorCodes.Busy, "Busy")]
    [InlineData(ServiceErrorCodes.CommandNotValidForState, "Command not valid for current state")]
    [InlineData(ServiceErrorCodes.RecipeSpecificationError, "Recipe specification related error")]
    [InlineData(ServiceErrorCodes.JobAborted, "Job aborted")]
    [InlineData(ServiceErrorCodes.JobStopped, "Job stopped")]
    [InlineData(ServiceErrorCodes.JobCancelled, "Job cancelled")]
    [InlineData(ServiceErrorCodes.LoadPortInUse, "Load port already in use")]
    [InlineData(ServiceErrorCodes.MissingCarrier, "Missing Carrier")]
    [InlineData(ServiceErrorCodes.WillBePerformed, "Action will be performed at earliest opportunity")]
    [InlineData(ServiceErrorCodes.CannotPerformNow, "Action can not be performed now")]
    [InlineData(ServiceErrorCodes.FailedDueToErrors, "Action failed due to errors")]
    [InlineData(ServiceErrorCodes.InvalidCommand, "Invalid command")]
    public void A_code_means_what_the_item_says(uint code, string meaning)
    {
        Assert.True(SecsCatalog.TryGetDataItem("ERRCODE", out var item));

        var text = code.ToString(CultureInfo.InvariantCulture);
        Assert.Equal(meaning, Assert.Single(item!.Codes, one => one.Value == text).Meaning);
    }

    [Fact]
    public void An_error_says_its_code_and_its_text()
    {
        Assert.Equal("3 no such job", new ServiceError(3, "no such job").ToString());
        Assert.Equal("no code no such job", new ServiceError(null, "no such job").ToString());
        Assert.Equal("0", new ServiceError(0, string.Empty).ToString());
        Assert.Throws<ArgumentNullException>(() => new ServiceError(3, null!));
    }

    private static IEnumerable<uint> Codes()
        => typeof(ServiceErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (uint)field.GetRawConstantValue()!);
}
