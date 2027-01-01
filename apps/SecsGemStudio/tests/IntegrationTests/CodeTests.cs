// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Codes;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;

namespace Barbatos.SecsGemStudio.IntegrationTests;

/// <summary>What is printed on a unit, and what a camera makes of it.</summary>
public sealed class CodeTests
{
    private readonly ICodePrinter _printer = new ServiceCollection().AddStudioCodes().BuildServiceProvider().GetRequiredService<ICodePrinter>();

    [Theory]
    [InlineData("L270101-0007-001", CodeSymbol.DataMatrix)]
    [InlineData("L270101-0007-001", CodeSymbol.Qr)]
    [InlineData("1", CodeSymbol.DataMatrix)]
    [InlineData("1", CodeSymbol.Qr)]
    [InlineData("cảm biến 01", CodeSymbol.Qr)]
    [InlineData("0123456789-0123456789-0123456789-0123456789-0123456789-01234", CodeSymbol.DataMatrix)]
    [InlineData("0123456789-0123456789-0123456789-0123456789-0123456789-01234", CodeSymbol.Qr)]
    public void WhatIsPrintedIsRead(string text, CodeSymbol symbol)
    {
        var code = _printer.Print(text, symbol)!;

        Assert.Equal(text, _printer.Read(code));
        Assert.Equal(code.Width * code.Height, code.Cells.Count);
        Assert.Equal(code.Width, code.Height);

        // With an empty border, which is a part of it: without one nobody finds it.
        var border = symbol == CodeSymbol.Qr ? 4 : 2;
        Assert.All(Enumerable.Range(0, code.Width), at => Assert.False(code.IsDark(at, border - 1) || code.IsDark(border - 1, at) || code.IsDark(code.Width - border, at)));
        Assert.Contains(Enumerable.Range(0, code.Width), at => code.IsDark(at, code.Height - border - 1));
    }

    [Fact]
    public void WhatIsScratchedIsNot()
    {
        var code = _printer.Print("L270101-0007-001", CodeSymbol.DataMatrix)!;

        Assert.Null(_printer.Read(code with { Cells = code.Cells.Select((isDark, at) => isDark && at % code.Width > code.Width / 2).ToValueList() }));
        Assert.Null(_printer.Read(code with { Cells = code.Cells.Map(_ => false) }));
    }

    [Fact]
    public void WhatDoesNotFitIsNotPrinted()
    {
        Assert.Null(_printer.Print(string.Empty, CodeSymbol.Qr));
        Assert.Null(_printer.Print(new string('x', 5000), CodeSymbol.Qr));
        Assert.Null(_printer.Print(new string('x', 5000), CodeSymbol.DataMatrix));
    }
}
