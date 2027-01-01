// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Codes;

/// <summary>The camera of a machine: it looks at the 2D code that is on a unit.</summary>
internal sealed class CodeKit(ICodePrinter printer) : INodeKit
{
    /// <inheritdoc/>
    public INodeSet Open(RunSetup setup) => new Set(printer);

    private sealed class Scan(ICodePrinter printer) : IStep
    {
        public ValueTask<string?> RunAsync(IStepContext context, CancellationToken cancellationToken)
        {
            var text = context.Filled("{unit.code}");
            var printed = printer.Print(text, context.Text("symbol") == "qr" ? CodeSymbol.Qr : CodeSymbol.DataMatrix)
                ?? throw context.Fail(IssueKinds.BadCode, null, ("code", text), ("rule", CodePattern.Rule(hasLot: true)));

            if ((decimal)context.Roll() * 100 < context.Number("percent"))
            {
                printed = Scratched(printed);
            }

            if (printer.Read(printed) is not { } read)
            {
                return ValueTask.FromResult<string?>("unreadable");
            }

            context.Output("code", new TextValue(read));
            return ValueTask.FromResult<string?>("read");
        }

        /// <summary>Takes the left half of the ink away, and with it the edge by which a reader finds the code.</summary>
        private static PrintedCode Scratched(PrintedCode code)
            => code with { Cells = code.Cells.Select((isDark, place) => isDark && place % code.Width > code.Width / 2).ToValueList() };
    }

    private sealed class Set(ICodePrinter printer) : INodeSet
    {
        public IReadOnlyDictionary<string, INodeExecutor> Executors { get; } = new Dictionary<string, INodeExecutor> { ["lot.scan"] = new Scan(printer) };

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
