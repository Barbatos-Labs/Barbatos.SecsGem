// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;
using ZXing;
using ZXing.Common;
using ZXing.Datamatrix;
using ZXing.Datamatrix.Encoder;
using ZXing.QrCode;

namespace Barbatos.SecsGemStudio.Codes;

/// <summary>Prints and reads 2D codes with ZXing.</summary>
internal sealed class CodePrinter : ICodePrinter
{
    // How many points of a camera a cell has. A reader wants more than one.
    private const int PointsPerCell = 4;

    private static readonly Dictionary<DecodeHintType, object> Hints = new()
    {
        [DecodeHintType.POSSIBLE_FORMATS] = new[] { BarcodeFormat.DATA_MATRIX, BarcodeFormat.QR_CODE },
        [DecodeHintType.CHARACTER_SET] = "UTF-8",
    };

    /// <inheritdoc/>
    public PrintedCode? Print(string text, CodeSymbol symbol)
    {
        if (text.Length == 0)
        {
            return null;
        }

        try
        {
            var (drawn, border) = symbol == CodeSymbol.Qr
                ? (new QRCodeWriter().encode(text, BarcodeFormat.QR_CODE, 0, 0, new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0, [EncodeHintType.CHARACTER_SET] = "UTF-8" }), 4)
                : (new DataMatrixWriter().encode(text, BarcodeFormat.DATA_MATRIX, 0, 0, new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0, [EncodeHintType.DATA_MATRIX_SHAPE] = SymbolShapeHint.FORCE_SQUARE }), 2);

            var (width, height) = (drawn.Width + (2 * border), drawn.Height + (2 * border));

            return new PrintedCode(width, height, Enumerable.Range(0, width * height)
                .Select(place => (X: (place % width) - border, Y: (place / width) - border))
                .Select(cell => cell.X >= 0 && cell.Y >= 0 && cell.X < drawn.Width && cell.Y < drawn.Height && drawn[cell.X, cell.Y])
                .ToValueList());
        }
        catch (Exception exception) when (exception is ArgumentException or WriterException or InvalidOperationException)
        {
            // It is too long, or has a letter in it that the code has not.
            return null;
        }
    }

    /// <inheritdoc/>
    public string? Read(PrintedCode code)
    {
        var (width, height) = (code.Width * PointsPerCell, code.Height * PointsPerCell);
        var points = new byte[width * height];

        for (var place = 0; place < points.Length; place++)
        {
            points[place] = code.IsDark(place % width / PointsPerCell, place / width / PointsPerCell) ? byte.MinValue : byte.MaxValue;
        }

        var seen = new BinaryBitmap(new GlobalHistogramBinarizer(new RGBLuminanceSource(points, width, height, RGBLuminanceSource.BitmapFormat.Gray8)));
        return new MultiFormatReader { Hints = Hints }.decode(seen)?.Text;
    }
}
