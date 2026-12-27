# Changelog

What each version brings to somebody who uses the packages. All of them have one version. The format
is [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions are
[semantic](https://semver.org/spec/v2.0.0.html): while the first number is 0, a minor version may
change the public API, and says so here.

## [0.1.0] - Unreleased

The first version, for .NET 8, 9 and 10 on Windows and Linux.

### Added

- **Messages** (`Core`): SECS-II items and messages, and a codec over pipelines and pooled memory.
- **The link** (`Hsms`): HSMS-SS, active and passive, with T3 to T8, the control messages and stream
  9; hosting, options and dependency injection. `Barbatos.SecsGem` is both of these and SML in one
  reference.
- **Formats** (`Serialization.Sml`, `.Json`, `.Xml`, `.Ini`): readers and writers, and a transcoder
  that reports what a conversion lost.
- **Mapping** (`Mapper`, `SourceGenerators`): C# types to items and back, by reflection or by generated code.
- **Reference data** (`Catalog`): 514 messages with their body structure and 388 data items with
  their formats and codes, and a check of a message against them.
- **GEM** (`Gem`): both ends. Communication and control states, status and data variables, equipment
  constants, reports and events, alarms, remote commands, traces, limits, terminal services, process
  programs, and spooling in memory or in files.
- **GEM 300**: carriers and load ports (`Carriers`, E87), wafers (`Substrates`, E90), process jobs
  (`ProcessJobs`, E40), control jobs (`ControlJobs`, E94), object services (`Objects`, E39) and the
  joins between them (`MaterialFlow`).
- **Performance**: equipment performance tracking (`PerformanceTracking`, E116), equipment states
  and their figures (`Productivity`, E10 and E79) and the join of the two (`PerformanceFlow`).
- **One stream each**: wafer maps (`WaferMap`), material status and handoff (`Material`), recipes
  (`Recipes`), recipe and parameter management (`ProcessDefinitions`, E139), data sets and tables
  (`DataSets`), file transfer (`ItemTransfer`), carrier and wafer ID readers (`Subsystems`, E99) and
  control programs (`ControlPrograms`).
- **Skills for AI coding agents**, in
  [`.claude/skills`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/tree/main/.claude/skills).

### Known limits

- The packages follow public sources and were not compared with the text of the SEMI standards. The
  [README](README.md#coverage-and-what-is-not-here) says for each what is firm and what is this
  library's own reading.
- HSMS-GS, SECS-I over a serial line, and stream 20 are not there.
