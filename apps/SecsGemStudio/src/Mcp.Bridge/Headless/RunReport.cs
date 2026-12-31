// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Text;
using System.Xml;
using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Headless;

/// <summary>Writes how it went in the way that build servers read: JUnit XML.</summary>
/// <remarks>There is no standard for it. This is the part that Jenkins, GitLab and Azure DevOps all have.</remarks>
internal static class RunReport
{
    public static string NameOf(CaseResult result) => result.Customer is { } customer ? $"{result.Scenario.Name} ({customer.Name})" : result.Scenario.Name;

    public static async Task WriteAsync(string file, SimulationProject project, IReadOnlyList<CaseResult> results)
    {
        var path = Path.GetFullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // In the memory first: a report that stops in the middle is worse than none.
        using var memory = new MemoryStream();

        await using (var xml = XmlWriter.Create(memory, new XmlWriterSettings { Async = true, Indent = true, Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false) }))
        {
            await xml.WriteStartDocumentAsync();
            xml.WriteStartElement("testsuites");

            foreach (var suite in results.GroupBy(result => result.Customer))
            {
                xml.WriteStartElement("testsuite");
                xml.WriteAttributeString("name", Clean(suite.Key is { } customer ? $"{project.Name} ({customer.Name})" : project.Name));
                xml.WriteAttributeString("tests", Text(suite.Count()));
                xml.WriteAttributeString("failures", Text(suite.Count(result => result.Outcome == CaseOutcome.Failed)));
                xml.WriteAttributeString("errors", "0");
                xml.WriteAttributeString("skipped", Text(suite.Count(result => result.Outcome == CaseOutcome.Skipped)));
                xml.WriteAttributeString("time", Seconds(suite.Aggregate(TimeSpan.Zero, (sum, result) => sum + result.Took)));

                foreach (var result in suite)
                {
                    Write(xml, project, result);
                }

                await xml.WriteEndElementAsync();
            }

            await xml.WriteEndElementAsync();
            await xml.WriteEndDocumentAsync();
        }

        await File.WriteAllBytesAsync(path, memory.ToArray());
    }

    private static void Write(XmlWriter xml, SimulationProject project, CaseResult result)
    {
        xml.WriteStartElement("testcase");
        xml.WriteAttributeString("classname", Clean(result.Customer is { } customer ? $"{project.Name}.{customer.Id}" : project.Name));
        xml.WriteAttributeString("name", Clean(result.Scenario.Name));
        xml.WriteAttributeString("time", Seconds(result.Took));

        if (result.Outcome != CaseOutcome.Passed)
        {
            var first = result.Why is [var why, ..] ? why : new Reason("stopped", "It was stopped.");
            xml.WriteStartElement(result.Outcome == CaseOutcome.Skipped ? "skipped" : "failure");
            xml.WriteAttributeString("message", Clean(first.Text));

            if (result.Outcome == CaseOutcome.Failed)
            {
                xml.WriteAttributeString("type", first.Code);
                xml.WriteString(Clean(string.Join("\n", result.Why)));
            }

            xml.WriteEndElement();
        }

        if (result.Trace.Length > 0)
        {
            xml.WriteElementString("system-out", Clean(result.Trace));
        }

        xml.WriteEndElement();
    }

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString("0.000", CultureInfo.InvariantCulture);

    /// <summary>Takes out what XML cannot hold, not even written as a number. A text from a machine may have any of it.</summary>
    private static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i]))
            {
                clean.Append(text, i++, 2);
            }
            else
            {
                clean.Append(XmlConvert.IsXmlChar(text[i]) ? text[i] : '\uFFFD');
            }
        }

        return clean.ToString();
    }
}
