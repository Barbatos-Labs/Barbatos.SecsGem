# Barbatos.SecsGem - API reference

One page per package, generated per release:

- [`Barbatos.SecsGem.Core`](src/Barbatos.SecsGem.Core/API-REFERENCE.md)
- [`Barbatos.SecsGem.Hsms`](src/Barbatos.SecsGem.Hsms/API-REFERENCE.md)
- [`Barbatos.SecsGem.Serialization.Sml`](src/Barbatos.SecsGem.Serialization.Sml/API-REFERENCE.md)
- [`Barbatos.SecsGem.Serialization.Json`](src/Barbatos.SecsGem.Serialization.Json/API-REFERENCE.md)
- [`Barbatos.SecsGem.Serialization.Xml`](src/Barbatos.SecsGem.Serialization.Xml/API-REFERENCE.md)
- [`Barbatos.SecsGem.Serialization.Ini`](src/Barbatos.SecsGem.Serialization.Ini/API-REFERENCE.md)
- [`Barbatos.SecsGem.Mapper`](src/Barbatos.SecsGem.Mapper/API-REFERENCE.md)
- [`Barbatos.SecsGem.SourceGenerators`](src/Barbatos.SecsGem.SourceGenerators/API-REFERENCE.md)
- [`Barbatos.SecsGem.Catalog`](src/Barbatos.SecsGem.Catalog/API-REFERENCE.md)
- [`Barbatos.SecsGem.Gem`](src/Barbatos.SecsGem.Gem/API-REFERENCE.md)
- [`Barbatos.SecsGem.WaferMap`](src/Barbatos.SecsGem.WaferMap/API-REFERENCE.md)
- [`Barbatos.SecsGem.DataSets`](src/Barbatos.SecsGem.DataSets/API-REFERENCE.md)
- [`Barbatos.SecsGem.Subsystems`](src/Barbatos.SecsGem.Subsystems/API-REFERENCE.md)
- [`Barbatos.SecsGem.ControlPrograms`](src/Barbatos.SecsGem.ControlPrograms/API-REFERENCE.md)
- [`Barbatos.SecsGem.ItemTransfer`](src/Barbatos.SecsGem.ItemTransfer/API-REFERENCE.md)
- [`Barbatos.SecsGem.Recipes`](src/Barbatos.SecsGem.Recipes/API-REFERENCE.md)
- [`Barbatos.SecsGem.ProcessDefinitions`](src/Barbatos.SecsGem.ProcessDefinitions/API-REFERENCE.md)
- [`Barbatos.SecsGem.Material`](src/Barbatos.SecsGem.Material/API-REFERENCE.md)
- [`Barbatos.SecsGem.Objects`](src/Barbatos.SecsGem.Objects/API-REFERENCE.md)
- [`Barbatos.SecsGem.Carriers`](src/Barbatos.SecsGem.Carriers/API-REFERENCE.md)
- [`Barbatos.SecsGem.Substrates`](src/Barbatos.SecsGem.Substrates/API-REFERENCE.md)
- [`Barbatos.SecsGem.ControlJobs`](src/Barbatos.SecsGem.ControlJobs/API-REFERENCE.md)
- [`Barbatos.SecsGem.ProcessJobs`](src/Barbatos.SecsGem.ProcessJobs/API-REFERENCE.md)
- [`Barbatos.SecsGem.MaterialFlow`](src/Barbatos.SecsGem.MaterialFlow/API-REFERENCE.md)
- [`Barbatos.SecsGem.PerformanceTracking`](src/Barbatos.SecsGem.PerformanceTracking/API-REFERENCE.md)
- [`Barbatos.SecsGem.Productivity`](src/Barbatos.SecsGem.Productivity/API-REFERENCE.md)
- [`Barbatos.SecsGem.PerformanceFlow`](src/Barbatos.SecsGem.PerformanceFlow/API-REFERENCE.md)
- [`Barbatos.SecsGem`](src/Barbatos.SecsGem/API-REFERENCE.md) (metapackage - no API of its own)

## Namespaces

| Namespace | Assembly | Contents |
| --- | --- | --- |
| `Barbatos.SecsGem` | Core | `SecsItem`, `SecsMessage`, `SecsFormat`, `MessageHeader`, exceptions |
| `Barbatos.SecsGem.Serialization` | Core | `ISecsFormatReader`, `ISecsFormatWriter`, `SecsTranscoder` |
| `Barbatos.SecsGem.Hsms` | Hsms | connection, decoder, transactions, timers, routing |
| `Barbatos.SecsGem.Mapping` | Mapper | `SecsSerializer`, attributes, converters |
| `Barbatos.SecsGem.Catalog` | Catalog | `SecsCatalog`, stream/function and data item reference data, and how firm each stream's is |
| `Barbatos.SecsGem.Gem` | Gem | GEM state models, object model and equipment service |
| `Barbatos.SecsGem.WaferMap` | WaferMap | stream 12: setup data, the three map data formats, both ends |
| `Barbatos.SecsGem.DataSets` | DataSets | stream 13: data sets that are opened by name, read in blocks and closed, or offered, by either end; S7F37 to F44, large process programs as data sets; and tables of items |
| `Barbatos.SecsGem.Subsystems` | Subsystems | stream 18: identifiers, tag data, attributes, commands and the 2D code condition of a carrier or wafer ID reader, both ends |
| `Barbatos.SecsGem.ControlPrograms` | ControlPrograms | stream 8: the boot program and the executive program, asked for and given by either end |
| `Barbatos.SecsGem.Recipes` | Recipes | stream 15: recipes downloaded, verified, selected, uploaded and deleted at a machine; recipe namespaces, for an end that has some; large recipes, whose bytes go by stream 13; and S6F25, the notification |
| `Barbatos.SecsGem.ProcessDefinitions` | ProcessDefinitions | stream 19, SEMI E139: a directory of process definition elements, the containers they travel in, and their deletion, resolution and verification |
| `Barbatos.SecsGem.ItemTransfer` | ItemTransfer | stream 21: files of any type and size, whole or in parts, sent and fetched by either end; the types and items there are; and the delete, which is the host's |
| `Barbatos.SecsGem.Material` | Material | streams 3 and 4: what a machine holds, found, lost and named material, the handshake at a port, transfer jobs, and what two machines say during one |
| `Barbatos.SecsGem.Objects` | Objects | SEMI E39: all of stream 14 in either direction - attributes, types, create, delete, attach, act, generic services - with S1F19, and S2F49, a remote command that carries an OBJSPEC |
| `Barbatos.SecsGem.Carriers` | Carriers | SEMI E87: carriers, load ports and the buffer, their state machines, the actions and the tags of stream 3 |
| `Barbatos.SecsGem.Substrates` | Substrates | SEMI E90: the substrate and location objects and their state machines; no messages of its own |
| `Barbatos.SecsGem.ControlJobs` | ControlJobs | SEMI E94: the control job object, its state machine, and S16F27, which commands it, at both ends |
| `Barbatos.SecsGem.ProcessJobs` | ProcessJobs | SEMI E40: the process job, its nine-state machine, and stream 16 at both ends |
| `Barbatos.SecsGem.MaterialFlow` | MaterialFlow | The joins between E87, E90, E40 and E94: a slot map becomes substrates, a job's ending reaches them, a lot waits for its boxes, and it runs the process jobs it lists |
| `Barbatos.SecsGem.PerformanceTracking` | PerformanceTracking | SEMI E116: a machine's modules, their three EPT states and nine transitions, the task a block keeps, and where the time went; no messages of its own |
| `Barbatos.SecsGem.Productivity` | Productivity | SEMI E10 and E79: the six equipment states, their roll-ups, the RAM metrics and OEE; no wire presence at all |
| `Barbatos.SecsGem.PerformanceFlow` | PerformanceFlow | The join between E116 and E10/E79: a module's EPT state drives the tool's six states, by way of the task it is on |
| `Barbatos.SecsGem.Serialization.Sml` / `.Json` / `.Xml` / `.Ini` | the four spokes | format readers and writers |
| `Microsoft.Extensions.DependencyInjection` | Hsms, Gem, WaferMap, DataSets, Subsystems, ItemTransfer, Recipes, ProcessDefinitions, Material, Objects, Carriers, Substrates, ControlJobs, ProcessJobs, MaterialFlow, PerformanceTracking, Mapper, spokes | `AddSecsGem`, `AddGemEquipment`, `AddWaferMapEquipment`, `AddDataSets`, `AddDataTables`, `AddSubsystemEquipment`, `AddSubsystemHost`, `AddControlPrograms`, `AddItemTransferEquipment`, `AddItemTransferHost`, `AddRecipes`, `AddRecipeExecutor`, `AddRecipeNamespaces`, `AddProcessDefinitions`, `AddPdeLibrary`, `AddPdeExecutor`, `AddMaterialHost`, `AddControlJobs`, `AddProcessJobEquipment`, `AddCarrierSubstrateBridge`, `AddProcessJobSubstrateBridge`, `AddControlJobCarrierBridge`, `AddPerformanceTracking`, `AddEnhancedServices`, `AddProductivityTracking`, `AddPerformanceProductivityBridge`, `AddSecsSml`, ... |