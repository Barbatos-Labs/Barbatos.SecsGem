# Barbatos.SecsGem.Objects - API reference

Namespace `Barbatos.SecsGem.Objects`, except where noted. Concepts and worked examples are in
[`README.md`](README.md); this page is member-by-member.

- [`ObjectServices`](#objectservices)
  - [What the methods return](#what-the-methods-return)
- [The objects](#the-objects)
  - [`IObjectProvider`](#iobjectprovider)
  - [`ObjectInMemoryProvider`](#objectinmemoryprovider)
  - [`CompositeObjectProvider`](#compositeobjectprovider)
  - [`ObjectErrors`](#objecterrors)
- [The model](#the-model)
  - [Names and attributes](#names-and-attributes)
  - [What a provider gets and gives](#what-a-provider-gets-and-gives)
  - [Services](#services)
  - [The codes](#the-codes)
- [`ServiceError`, `ServiceErrorCodes`](#serviceerror-serviceerrorcodes)
- [S2F49, the enhanced remote command](#s2f49-the-enhanced-remote-command)
- [Registration](#registration)

## `ObjectServices`

`sealed class`. Asks and answers; one class because every message of stream 14 travels both ways.
Not disposable. Every method ends with an optional `CancellationToken`, left out below.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ObjectServices(HsmsConnection connection, IObjectProvider? provider = null, ILogger<ObjectServices>? logger = null)` | A `null` provider makes an end that only asks. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | Fourteen: every primary of stream 14 but S14F21, and S1F19. For an end that has a provider. |
| `HandledCompletions` | `static IReadOnlyList<(byte Stream, byte Function)>` | S14F21, for every end that asks for services. |
| `CanAnswer` | `bool { get; }` | Whether a provider was given. |
| `Provider` | `IObjectProvider? { get; }` | What this end answers out of: the composite of them all where several packages brought one. |
| `AnswerMultiBlockInquiry` | `Func<uint, uint, ObjectServiceGrant> { get; set; }` | Answers S14F23, given the `DATAID` and the length. Grants everything by default. |
| `ServiceCompleted` | `event EventHandler<ObjectServiceCompletedEventArgs>?` | S14F21 arrived. Never raised for one that could not be read. With nobody listening the answer is `UnknownDataId`. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction)` | Answers a request. |
| `GetObjectTypesAsync` | `ValueTask<ObjectListReply> (string objectSpecification = "")` | S14F5. |
| `GetObjectIdsAsync` | `ValueTask<ObjectListReply> (string objectType, IReadOnlyList<ObjectQualifier>? qualifiers = null)` | S14F1, asking for nothing but `ObjID`. |
| `GetAttributeNamesAsync` | `ValueTask<ObjectNamesReply> (IReadOnlyList<string>? objectTypes = null, string objectSpecification = "")` | S14F7. No type named is every type. |
| `GetAttributesAsync` | `ValueTask<ObjectStatus> (ObjectAttributeRequest request, Action<IReadOnlyList<ObjectAttributeValues>> read)` | S14F1. An object there is none of is an error in the status, and not among the objects. |
| `GetAttributesAsync` | `ValueTask<ObjectStatus> (string objectType, string objectId, IReadOnlyList<string> attributes, Action<ObjectAttributeValues> read)` | S14F1 for one object. `read` is not called when there is none. A reply about another object throws. |
| `SetAttributesAsync` | `ValueTask<ObjectStatus> (ObjectAttributeWrite write, Action<IReadOnlyList<ObjectAttributeValues>>? read = null)` | S14F3. `read` gets the attributes as they are now, set or not. |
| `SetAttributesAsync` | `ValueTask<ObjectStatus> (string objectType, string objectId, IReadOnlyList<ObjectAttribute> attributes)` | S14F3 for one object. |
| `GetAttributeDataAsync` | `ValueTask<IReadOnlyList<ServiceError>> (string objectType, IReadOnlyList<string> objectIds, IReadOnlyList<string> attributes, Action<IReadOnlyList<IReadOnlyList<SecsItem>>> read)` | S1F19: a row for each object, a value for each attribute, no names. Another number of either than was asked for throws. |
| `CreateAsync` | `ValueTask<ObjectCreateReply> (string objectType, IReadOnlyList<ObjectAttribute> attributes, Action<IReadOnlyList<ObjectAttribute>>? read = null, string objectSpecification = "")` | S14F9. An `ObjID` among the attributes asks for a name. |
| `DeleteAsync` | `ValueTask<ObjectStatus> (string objectSpecification, IReadOnlyList<ObjectAttribute>? attributes = null, Action<IReadOnlyList<ObjectAttribute>>? read = null)` | S14F11. The attributes are what the object has to be, or it stays. |
| `AttachAsync` | `ValueTask<ObjectAttachReply> (string objectSpecification, IReadOnlyList<ObjectAttribute>? attributes = null, Action<IReadOnlyList<ObjectAttribute>>? read = null)` | S14F13. A yes with no token throws. |
| `ActOnAttachedAsync` | `ValueTask<ObjectStatus> (string objectSpecification, ObjectCommand command, uint token, IReadOnlyList<ObjectAttribute>? attributes = null, Action<IReadOnlyList<ObjectAttribute>>? read = null)` | S14F15. |
| `ActOnSupervisedAsync` | `ValueTask<ObjectStatus> (string objectSpecification, ObjectCommand command, string targetSpecification, IReadOnlyList<ObjectAttribute>? attributes = null, Action<IReadOnlyList<ObjectAttribute>>? read = null)` | S14F17. |
| `RequestServiceAsync` | `ValueTask<ObjectServiceReply> (ObjectServiceRequest request, Action<IReadOnlyList<ObjectParameter>>? read = null)` | S14F19. S14F20 has its `SVCACK` twice, and two that differ throw. |
| `CompleteServiceAsync` | `ValueTask<ObjectDataAcknowledgement> (ObjectServiceCompletion completion)` | S14F21, from the end that did the service. |
| `InquireAsync` | `ValueTask<ObjectServiceGrant> (uint dataId, uint length)` | S14F23. Not needed on HSMS. |
| `GetServiceNamesAsync` | `ValueTask<ObjectNamesReply> (IReadOnlyList<string>? objectTypes = null, string objectSpecification = "")` | S14F25. |
| `GetServiceParameterNamesAsync` | `ValueTask<ObjectNamesReply> (string objectType, IReadOnlyList<string>? services = null, string objectSpecification = "")` | S14F27. |

An `objectSpecification` says whose objects are meant, and empty is the other end's own.

**What `read` is given is gone when it returns.** A value is a view into the reply, and the reply is
disposed with the call. Copy inside the callback.

**A reply that cannot be read throws `SecsException`**, with `read` not called.

### What the methods return

| Type | Members |
| --- | --- |
| `ObjectStatus` | `Acknowledgement` (`OBJACK`), `Errors` (`IReadOnlyList<ServiceError>`), `IsSuccessful` |
| `ObjectListReply` | `Names`, `Status` |
| `ObjectNamesReply` | `Lists` (of `ObjectNameList`: `Owner`, `Names`), `Status`, and `[owner]` for one owner's names, empty when the reply does not have it |
| `ObjectAttributeValues` | `ObjectId`, `Attributes`, `Find(name)` - the value, or `null` |
| `ObjectCreateReply` | `ObjectSpecification` - what to call the object from now on - and `Status` |
| `ObjectAttachReply` | `Token` (`uint?`), `Status` |
| `ObjectServiceReply` | `Acknowledgement` (`SVCACK`), `LinkId` (`uint?`), `Errors`, `IsAccepted` - done or begun |

## The objects

### `IObjectProvider`

`interface`. Four members to write; the others refuse until they are overridden. Each is awaited
inside a transaction, so none should take long.

| Member | Signature | For |
| --- | --- | --- |
| `GetObjectTypesAsync` | `ValueTask<IReadOnlyList<string>> (CancellationToken)` | Every type, those with no object at the moment included. |
| `GetAttributeNamesAsync` | `ValueTask<IReadOnlyList<string>> (string objectType, CancellationToken)` | Every attribute of a type, without `ObjType` and `ObjID`. |
| `GetInstancesAsync` | `ValueTask<IReadOnlyList<string>> (string objectType, CancellationToken)` | The identifiers. |
| `ReadAsync` | `ValueTask<IReadOnlyList<ObjectAttribute>?> (ObjectName name, IReadOnlyList<string> attributes, CancellationToken)` | `null` when there is no such object. Here an empty list **is** none, and asks whether the object exists. |
| `WriteAsync` | `ValueTask<IReadOnlyList<ServiceError>> (ObjectName name, IReadOnlyList<ObjectAttribute> attributes, CancellationToken)` | S14F3. All of it or none of it. Default: each attribute is read-only. |
| `CreateAsync` | `ValueTask<ObjectCreateResult> (ObjectCreateRequest, CancellationToken)` | S14F9. Default: `UnsupportedOption`. |
| `DeleteAsync` | `ValueTask<IReadOnlyList<ServiceError>> (ObjectName name, IReadOnlyList<ObjectAttribute> attributes, CancellationToken)` | S14F11. Default: `UnsupportedOption`. The attributes have been compared with the object by then. |
| `FindOwnerAsync` | `ValueTask<IObjectProvider?> (IReadOnlyList<ObjectName> owner, CancellationToken)` | The objects inside another object. Default: there are none. |
| `AttachAsync` | `ValueTask<ObjectAttachResult> (ObjectAttachRequest, CancellationToken)` | S14F13. Default: refuses. |
| `ActOnAttachedAsync` | `ValueTask<ObjectActionResult> (ObjectAttachedActionRequest, CancellationToken)` | S14F15. Default: refuses. The token is the provider's to check. |
| `ActOnSupervisedAsync` | `ValueTask<ObjectActionResult> (ObjectSupervisedActionRequest, CancellationToken)` | S14F17. Default: refuses. |
| `GetServiceNamesAsync` | `ValueTask<IReadOnlyList<string>> (string objectType, CancellationToken)` | S14F25. Default: none. |
| `GetServiceParameterNamesAsync` | `ValueTask<IReadOnlyList<string>> (string objectType, string service, CancellationToken)` | S14F27. Default: none. |
| `CreatesWithServiceAsync` | `ValueTask<bool> (string objectType, string service, CancellationToken)` | Whether an S14F19 may name an object that is not there, because the service makes it. Default: `false`, and that request is `NoSuchObject`. |
| `RequestServiceAsync` | `ValueTask<ObjectServiceResult> (ObjectServiceRequest, CancellationToken)` | S14F19. Default: `UnknownService`. |

`ObjectServices` settles everything that is the same for every provider before it asks one: a name
is known, an object exists, a condition is met. `ObjectAttributeNames` has the two attributes it
answers for itself, `ObjectType` (`"ObjType"`) and `ObjectId` (`"ObjID"`).

### `ObjectInMemoryProvider`

`sealed class : IObjectProvider`. Values are kept as encoded bytes, because an item belongs to its
message and a store outlives every message.

| Member | Signature | Notes |
| --- | --- | --- |
| `AddType` | `void AddType(string objectType)` | For a type that has no object yet. A host can create only an object of a declared type. |
| `Add` | `void Add(ObjectName name)` | Adds an object with no attributes, or replaces one. Declares its type. |
| `Set` | `bool Set(ObjectName name, string attribute, SecsItem value)` | `false` when there is no such object. The item is copied and stays the caller's. |
| `Clear` | `void Clear()` | |
| `Count` | `int { get; }` | |
| `AllowNewAttributes` | `bool { get; set; }` | `false` by default: a host cannot set an attribute the object does not have. |

### `CompositeObjectProvider`

`sealed class : IObjectProvider`. `CompositeObjectProvider(params IObjectProvider[] providers)`;
`Providers` has them in order.

A question about a type goes to the provider that has the type. Where two have the same one their
objects are listed together, and a question about an object goes to the first that has it. A create
is offered to each provider of the type until one does not answer `UnsupportedOption`.

### `ObjectErrors`

`static class`. The errors a provider needs, with the code and a sentence: `UnknownType(type)`,
`UnknownInstance(type, id)`, `UnknownAttribute(type, name)`, `ReadOnly(name)`, `InvalidValue(name)`,
`Unsupported(what)`, and `NotSettable(type, attributes, known, settable)`, which gives one for each
attribute that is unknown or read-only.

## The model

### Names and attributes

| Type | Members |
| --- | --- |
| `ObjectName` | `readonly record struct (string ObjectType, string ObjectId)`. `static Format(params ObjectName[] path)` writes an `OBJSPEC` and `static TryParse(string, out IReadOnlyList<ObjectName>)` reads one, `false` when a part has no identifier. |
| `ObjectAttribute` | `Name` (`ATTRID`), `Value` (`ATTRDATA`, a whole `SecsItem`) |
| `ObjectQualifier` | `Name`, `Value`, `Relation` - a condition an object has to meet |
| `ObjectAttributeRequest` | `ObjectType`, `ObjectIds`, `Qualifiers`, `Attributes`, `ObjectSpecification`. Empty lists ask for every one. |
| `ObjectAttributeWrite` | `ObjectType`, `ObjectIds`, `Attributes`, `ObjectSpecification`. No object named sets every one. |
| `ObjectParameter` | `Name`, `Value` (`SecsItem`), `Text` - the value as text, or `null` for a list or several numbers - and `static Of(name, string)`, `Of(name, uint)` |

Ownership, in two rules: a value you give this library is disposed with the message it travels in; a
value it gives you is a view that ends when the call returns.

### What a provider gets and gives

| Type | Members |
| --- | --- |
| `ObjectCreateRequest` | `ObjectType`, `ObjectId` (`null` when none was sent), `Attributes` without those two |
| `ObjectCreateResult` | `static Created(id)`, `static Refused(errors)`; `ObjectId`, `Errors` |
| `ObjectAttachRequest` | `Target`, `Attributes` |
| `ObjectAttachResult` | `static Attached(token, attributes?)`, `static Refused(errors)`; `Token`, `Attributes`, `Errors` |
| `ObjectAttachedActionRequest` | `Target`, `Command`, `Token`, `Attributes` |
| `ObjectSupervisedActionRequest` | `Supervisor`, `Command`, `TargetSpecification`, `Attributes` |
| `ObjectActionResult` | `static Done(attributes?)`, `static Refused(errors)`; `Attributes`, `Errors` |

A `Refused` with no error throws: a refusal says why.

### Services

| Type | Members |
| --- | --- |
| `ObjectServiceRequest` | `Service`, `Parameters`, `ObjectSpecification`, `OperationId`, `DataId`, and `Target`, filled in for a provider after the object was found |
| `ObjectServiceResult` | `Acknowledgement`, `LinkId`, `Parameters`, `Errors`, `static From(code, errors)` |
| `ObjectServiceCompletion` | `OperationId`, `LinkId`, `Acknowledgement`, `Parameters`, `Errors`, `DataId` |
| `ObjectServiceCompletedEventArgs` | `Completion`, and `Acknowledgement` to set - what S14F22 says, `Accepted` unless a handler says otherwise |

### The codes

| Enum | Members |
| --- | --- |
| `ObjectAcknowledgement` | `OBJACK`: `Successful` 0, `Error` 1, `Other` 2 - every reserved code |
| `ObjectAttributeRelation` | `ATTRRELN`, said of the value sent: `ValueEquals` 0, `ValueDiffers` 1, `ValueIsLess` 2, `ValueIsLessOrEqual` 3, `ValueIsGreater` 4, `ValueIsGreaterOrEqual` 5, `ValueIsInSet` 6, `ValueIsNotInSet` 7. A relation that is none of these is an error. |
| `ObjectCommand` | `OBJCMD`: `Attach` 1, `Detach` 2, `Reattach` 3, `SetAttributes` 4. Not confirmed by a second source. |
| `ObjectServiceAcknowledgement` | `SVCACK`: `Completed` 0, `UnknownService` 1, `CannotPerformNow` 2, `InvalidParameter` 3, `CompletionLater` 4, `NotCompleted` 5, `NoSuchObject` 6, `Other` 7 |
| `ObjectDataAcknowledgement` | `DATAACK`: `Accepted` 0, `UnknownDataId` 1, `InvalidParameter` 2 |
| `ObjectServiceGrant` | `GRANT`: `Granted` 0, `Busy` 1, `NoSpace` 2, `DuplicateDataId` 3, `Other` 4 |

## `ServiceError`, `ServiceErrorCodes`

What is wrong, as a service says it: an `ERRCODE` and an `ERRTEXT`. Shared by the packages for the
material standards.

`ServiceError(uint? code, string text)`, `sealed class`: `Code`, `null` when none was given or it
could not be read, and `Text`.

`ServiceErrorCodes`, `static class` of `const uint`: the item's general codes, 0 to 50,
`FirstUserDefined` and `LastUserDefined`, and the four about actions, 32768 to 32771. A code and not
an enum, because a machine may define its own.

## S2F49, the enhanced remote command

GEM's S2F41 with an `OBJSPEC` in front, host to equipment. Unlike stream 14 this has a direction, so
it has two classes rather than one.

### `EnhancedServicesHost`

`sealed class`. The asking end. Declares no handlers, because a host answers nothing here.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `EnhancedServicesHost(HsmsConnection connection, ILogger<EnhancedServicesHost>? logger = null)` | |
| `CommandAsync` | `ValueTask<EnhancedCommandResult> CommandAsync(string objectSpecification, string command, IReadOnlyList<ObjectParameter>? parameters = null, uint dataId = 0, CancellationToken = default)` | S2F49. Read `IsAccepted`, not the code: `CompletionLater` is a success. `Parameters` keeps every entry of S2F50's list in order. An `HCACK` that cannot be read throws `SecsException`; a reserved one is `Other`, logged. |

### `EnhancedServicesEquipment`

`sealed class`. The answering end. No connection of its own - it answers transactions handed to it.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `EnhancedServicesEquipment(IEnhancedServiceProvider provider, ILogger<EnhancedServicesEquipment>? logger = null)` | |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S2F49 alone, which is none of GEM's own. |
| `Provider` | `IEnhancedServiceProvider { get; }` | |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken = default)` | |

A handler that throws is logged and answered with `CannotPerformNow`, as GEM does for S2F41.

### `IEnhancedServiceProvider`

`interface`. One method, with a default that refuses.

| Member | Signature | Default |
| --- | --- | --- |
| `CommandAsync` | `ValueTask<EnhancedCommandResult> (EnhancedCommandRequest, CancellationToken)` | `InvalidCommand` |

**The control state is yours to check** in `CommandAsync`: this package cannot see GEM's.

### `EnhancedInMemoryProvider`

`sealed class : IEnhancedServiceProvider`. Enough for a simulator.

| Member | Signature | Notes |
| --- | --- | --- |
| `Objects` | `IReadOnlyCollection<string> { get; }` | |
| `AddObject` | `void AddObject(string objectSpecification)` | Also done by `SetCommand`. |
| `SetCommand` | `void SetCommand(string objectSpecification, string command, Func<EnhancedCommandRequest, EnhancedCommandResult> handler)` | |
| `Clear` | `void Clear()` | |

An undeclared object gets `NoSuchObject` and an unregistered command `InvalidCommand`.

### The enhanced model

| Type | Members |
| --- | --- |
| `EnhancedCommandRequest` | `ObjectSpecification`, `Command`, `DataId`, `Parameters` (`ObjectParameter`, whose value is any item) |
| `EnhancedCommandResult` | `Acknowledgement`, `Parameters`, `IsAccepted`, `static From(code)` |
| `EnhancedParameterResult` | `Name` (`string?`, `null` only for a part that has none), `Acknowledgement`, `Parts` - the answer for each part of a value that was a list |

| Enum | Members |
| --- | --- |
| `EnhancedCommandAcknowledgement` | `Accepted` 0, `InvalidCommand` 1, `CannotPerformNow` 2, `InvalidParameter` 3, `CompletionLater` 4, `AlreadyInDesiredCondition` 5, `NoSuchObject` 6, `Other` 7 - every code E5 reserves (7 to 63) |
| `EnhancedParameterAcknowledgement` | `CEPACK`: `Accepted` 0, `NameDoesNotExist` 1, `IllegalValue` 2, `IllegalFormat` 3, `NotValidAsUsed` 4, `Error` 5 - the first reserved code, so every reserved code and an unreadable one read as it |

`EnhancedCommandAcknowledgement` is spelled like GEM's `GemHostCommandAcknowledgement` on purpose,
and is a second enum because this package does not depend on GEM. Its code 6 is the one GEM can
never produce. Both enums are held against the catalogue's tables in
`ObjectsAgainstTheCatalogueTests`.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Extensions on `ISecsGemBuilder`.

| Method | What it adds |
| --- | --- |
| `AddObjectServices()` | `ObjectServices` for an end that only asks, and a handler for S14F21. |
| `AddObjectProvider()` | The same with `ObjectInMemoryProvider`, and handlers for all of `HandledMessages`. |
| `AddObjectProvider<TProvider>()` | The same with a provider of your own. |
| `AddEnhancedServices()` | `EnhancedServicesHost`, for a host. Declares nothing. |
| `AddEnhancedServiceProvider<TProvider>()` | `EnhancedServicesEquipment` over your provider, and a handler for S2F49. |

**Object providers compose.** Each call adds one beside those already there, the same type only
once, and `ObjectServices` gets them all behind a `CompositeObjectProvider`. The messages are
declared once however many there are.

**The enhanced registration takes one provider**: a command goes to one application. A second call
with a different one keeps the first.
