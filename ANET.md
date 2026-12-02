# ANet fork (TIAC_Writer)

Branch `anet` of `heilingbrunner/tiaportal-mcp`, forked at `684969a`. Server version `0.2.6.0`.
Local only - nothing is pushed.

The fork adds what renaming objects in a real project needed and upstream did not have. All
additions live in files of their own (`*.AnetFork.cs`, `SimaticMl.cs`, `PathMatch.cs`,
`BatchRename.cs`, `Test9SimaticMl.cs`) so a merge from upstream stays trivial; the few edits to upstream files are
listed at the end.

## New tools (all but `CompileBlock` and `GetTechnologicalObjects` need `--allow-write`)

| Tool                        | How                    | Notes                                                                     |
| --------------------------- | ---------------------- | ------------------------------------------------------------------------- |
| `RenameBlockGroup`          | setter `Name`          | sibling group of the new name is rejected                                 |
| `RenameTypeGroup`           | setter `Name`          | same                                                                      |
| `RenameTagTableGroup`       | setter `Name`          | same                                                                      |
| `RenameTechnologicalObject` | setter `Name`          | by name; a block or technology object of the new name is rejected         |
| `SetNetworkText`            | export, edit, import   | title and/or comment of one network; `dryRun` defaults to true            |
| `ReplaceNetworkText`        | export, edit, import   | `find=replace` pairs in one pass; scope `networks` or `all` (block title/comment, GRAPH texts); `dryRun` |
| `RenameMembers`             | export, edit, import   | members of a block interface, DB or PLC data type plus references; `dryRun` |

| `RenameTags`                | setter `Name`, batch   | by name across all tables, swap without temp names, one transaction; `dryRun` |
| `RenameObjects`             | setter `Name`, batch   | blocks, technology objects and PLC data types by name, swap; `dryRun`     |
| `SetTagComment`             | setter                 | comment of one tag                                                        |
| `ReplaceTagComments`        | setter, batch          | `find=replace` pairs in one pass over a table or all tables; `dryRun`     |
| `RenameWatchTableGroup`     | setter `Name`          | sibling group of the new name is rejected                                 |
| `GetTechnologicalObjects`   | read                   | name, DB number and attributes of every technology object                 |
| `CompileBlock`              | `ICompilable`          | one block or one block group; refuses fail-safe blocks; names what is still inconsistent afterwards; F-signature before/after (`failsafe`) |

`RenameTagTable`, `UpdateTag`, `RenameWatchTable` and every tool that takes a tag table, tag or watch
table path now also find tables whose name contains `/` (upstream split the path at the last `/`).

`GetProject` no longer fails on projects whose attributes hold Openness objects: attribute values
that the JSON serializer cannot write are reported as text (`Helper.GetAttributeList`).

## WinCC Unified item types, fonts, script dynamizations, text lists (0.2.7.0)

Extends the screen tools of 0.2.6.0; what was "not available" there is now covered except screen
copies and templates, which Openness V21 does not offer. Checked by reflection over the V21
assemblies; nothing of this section ran against a TIA Portal yet.

- __Item types.__ `type` is any concrete item class of `Siemens.Engineering.WinCCUnified` without
  its `Hmi` prefix, found by reflection at the first call, so the list follows the installed
  Openness: Button, IOField, SymbolicIOField, Text, Label, TextBox, Rectangle, Circle, Ellipse,
  Line, Polyline, GraphicView, Bar, Slider, Gauge, Clock, ToggleSwitch, CheckBoxGroup,
  RadioButtonGroup, ListBox, TouchArea, AlarmIndicator, ScreenWindow, AlarmControl,
  AlarmLineControl, TrendControl, WebControl, MediaControl and the diagnosis controls. `HmiText`
  has no `BackColor`; `Label` is the text with background, border and padding. `Faceplate` is
  `HmiFaceplateContainer`, created with `Create<T>(name, containedTypeValue)` from `faceplateType`.
- __Geometry__ follows the class: left/top/width/height, or centre and radius (circle, `width` is
  the diameter), or centre and two radii (ellipse, inscribed in left/top/width/height).
- __Dotted paths.__ `Font` is a part (`HmiFontPart`: `Size`, `Weight`, `Name`, `Italic`,
  `Underline`, `StrikeOut`), so `"Font.Size": 16` walks into the part. A segment that is a
  composition with `Find(string)` takes the next segment as an entry: `Interface.Speed.Value` is
  the value of the faceplate interface entry `Speed` (the interface has no `Create`; its entries
  come from the faceplate type). The same paths work in `dynamizations` and in
  `SetHmiItemAttribute`, which now also converts colours.
- __Dynamizations__ are a tag name or an object: `{"tag": "X"}`, `{"tag": "X", "indirect": true}`
  (`UseIndirectAddressing`), `{"tag": "X", "resourceList": "L"}` (`ResourceListDynamization`) or
  `{"script": "return ...;", "trigger": "T1s"}` (`ScriptDynamization`; trigger is a `TriggerType`
  name: Disabled, T100ms, T250ms, T500ms, T1s, T2s, T5s, T10s, AutomaticTags; without it the
  trigger TIA Portal sets stays). A colour or the visibility by state is a script dynamization,
  no layers or helper tags. A dynamization replaces the one the property had.
  `SetHmiItemDynamization` does the same on an existing item or screen.
- __Script check.__ After a script is written (dynamization or event) `SyntaxCheck()` runs; its
  errors are reported in the item detail `ScriptCheck` (or as a warning) and the script is kept.
- __Screens.__ `CreateHmiScreen` takes `events` (`Loaded`, `Unloaded`, `Tapped`, `ContextTapped`)
  and creates screen groups of `groupPath` that do not exist. `SetHmiRuntimeSetting` sets one
  property of `HmiSoftware.RuntimeSettings`, e.g. `StartScreen` (the screen must exist).
- __Text lists.__ `HmiTextListComposition` has `Find`, `Export(folder, file)` and
  `Import(folder, file)` and no `Create`: a list is added by exporting, editing and importing.
- __HMI tags.__ `UpdateHmiTag` takes `attributes` - `Name=Value` pairs of writable `HmiTag`
  properties: `InitialValue`, `LinearScaling`, `PlcStartValue`, `PlcEndValue`, `HmiStartValue`,
  `HmiEndValue`, `Persistent`, ... An object-typed value takes the type it holds now, else text.

Not done: mapping tables of a tag dynamization (`ValueConverter.MappingTable`, range and bitmask
entries) and flashing dynamizations - their entry semantics (`RangeType` is read-only) need a
running TIA Portal to pin down; a script dynamization covers the same cases. Trigger tag lists of
a script (`Trigger.Tags` is typed `object`). Graphics themselves (a GraphicView names a graphic of
the project).

To verify against a running TIA Portal first: an item of each new kind (Label, ScreenWindow with
`Screen`, Faceplate with a real type), `Font.Size` through the part, a script dynamization with a
trigger and what the colour value of a script has to look like, `SyntaxCheck()` output,
`Interface.<entry>.Value` with a text value, `UpdateHmiTag` with `InitialValue` on an internal tag,
`SetHmiRuntimeSetting StartScreen`, and the text list file format.

## WinCC Unified screens and screen items (0.2.6.0)

Creating and deleting screens and the items on them, next to the tag, alarm and attribute tools.
`softwarePath` names the HMI software; every tool defaults to `dryRun=true`. Openness V21 creates a
screen with `HmiScreenComposition.Create(name)` and an item with `ScreenItems.Create<T>(name)`; it
offers no copy of a screen and no screen template (checked by reflection over the V21 assemblies),
so a new screen is empty and gets its items from `CreateHmiScreenItems`.

| Tool                                  | What it does                                                                                     |
| ------------------------------------- | ------------------------------------------------------------------------------------------------ |
| `CreateHmiScreen` / `DeleteHmiScreen` | screen at the root or in a screen group, optional width and height; delete lists the script lines of other screens that hold the name as a string |
| `CreateHmiScreenItems`                | batch from a JSON array: `type` (Button, IOField, Text, Rectangle, Circle), `name`, `left`, `top`, `width`, `height`, optional `text`, `properties`, `dynamizations`, `events` |
| `DeleteHmiScreenItems`                | batch by name; the dry run reports type, dynamizations and scripts of each item                  |

The items come as JSON, not in the `;`/`|` batch format of the tag tools, because event scripts
hold both characters. `properties` holds further properties by their Openness name (`BackColor`,
`Visible`, `ProcessValue`, `IOFieldType`, `BorderWidth`, ...) with the value as text: an enum by
name, a colour as `#RRGGBB` or `#AARRGGBB`, numbers and booleans in invariant culture.
`dynamizations` maps a property to an HMI tag (a `TagDynamization`), `events` an event to its
JavaScript (`Tapped`, `Down`, `Up`, ... as the `EventHandlers` enum of the type names them). A
circle has no left/top/width/height in Openness but a centre and a radius: `width` is taken as the
diameter and the circle is inscribed in the square at `left`/`top`. There is no "system function"
object in the API; an event is always a script, and the Writer writes the script as given.

Every item is checked before anything is created, in the dry run as well: the name must be free on
the screen, the text needs a type with a `Text` property, every property and dynamization target
must be a writable property of the Openness class (found by reflection, `HmiScreenSpecs.Problem`),
every event must be one of the enum of the type, and every tag of a dynamization must exist as an
HMI tag. Items that fail are reported and skipped, the others go through; an item TIA Portal refuses
while it is set up is deleted again; a batch where no item can go through fails as a whole.

Not available: screen copies and templates, items of other types (faceplates, graphic views, text
boxes, ...), dynamizations other than by tag, property events, system functions as event handlers,
texts in more than one language in one call (pass `culture` and call again).

Verified without TIA Portal: the parsing and the rules (`Test14HmiScreenSpecs`, against stand-in
types shaped like the Openness classes), build, registration; the Openness members used
(`HmiScreenComposition.Create`, `HmiScreenItemBaseComposition.Create<T>`,
`Dynamizations.Create<TagDynamization>`, the `EventHandlers.Create(enum)` of each type and
`IHmiScript.ScriptCode`, the geometry and colour properties) were checked against the V21 assemblies
by reflection. Not verified against a running TIA Portal: everything else - whether a created item
takes its geometry before it is placed, whether `SetAttribute` accepts a `System.Drawing.Color`,
whether an event script written through `IHmiScript.ScriptCode` compiles, and what TIA Portal does
with a screen of width 0.

## WinCC Unified tag tables, tags and alarms (0.2.5.0)

Creating, changing and deleting, next to the rename, binding and dynamization tools of 0.2.1.x.
Modelled on the `hmi_write` of Czarnak/tia-portal-mcp (MIT) and its live findings of 2026-10-14.
`softwarePath` names the HMI software; every tool defaults to `dryRun=true`.

| Tool                                                           | What it does                                                                                   |
| -------------------------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| `CreateHmiTagTable` / `RenameHmiTagTable` / `DeleteHmiTagTable` | tag tables at the root or in a group; delete names the tags that go with the table            |
| `CreateHmiTags`                                                | batch: `name=plcPath` bound to the PLC (data type derived), `name:dataType` internal            |
| `UpdateHmiTag`                                                 | connection, PLC path, data type (internal), acquisition cycle of one tag                       |
| `DeleteHmiTags`                                                | batch; the dry run lists the dynamizations, script lines and alarms that use each tag          |
| `CreateHmiAlarms`                                              | batch of discrete (`name|triggerTag|bitNumber|eventText`) or analog (`name|triggerTag|condition|value|eventText`) alarms |
| `UpdateHmiAlarm`                                               | name, trigger, bit or condition and value, class, priority, event and info text of one alarm   |
| `DeleteHmiAlarms`                                              | batch                                                                                          |

Batches fail closed per item (`Items`, each with `Ok`, `Message`, `Details`): a tag whose name
is taken or whose PLC path does not start at a tag or block of `plcSoftwarePath` (required for
bound tags), an alarm whose trigger tag does not exist, are reported and skipped; the others go
through. A tag whose PLC path TIA Portal does not accept (`PlcTag` reads back empty) and an alarm
TIA Portal does not accept are deleted again. A batch where no item can go through fails as a
whole. Bound tags take the only connection of the device, or the one named in `connection`;
binding never creates a connection. Event texts are written as TIA Portal stores them
(`<body><p>...</p></body>`, escaped), info texts as given; with several project languages pass
`culture`. The batch separators `;` and `|` cannot appear inside a name or text.

Not available: indirect addressing (Openness V21 exposes no index tag on `HmiTag`, only
`DBNameMultiplexing`), comments and display names of tags, the second to ninth event text.

Verified without TIA Portal: the parsing in `HmiSpecs` (`Test13HmiSpecs`), build, registration;
the Openness members used (`Tags.Create(name, table)`, `DiscreteAlarms.Create`,
`RaisedStateTag`, `RaisedStateTagBitNumber`, `Condition`, `ConditionValue`, `AlarmClass`,
`Priority`, `EventText.Items`) were checked against the V21 assemblies. Not verified against a
running TIA Portal: everything else - whether a tag created by `Tags.Create(name, table)` lands
in that table, the notation `PlcTag` wants (seen live for `SetHmiTagPlcTags`: `"DB".member`),
whether `AcquisitionCycle` takes `T1s`, and the event text markup.

## Project archives (0.2.4.0)

`ArchiveProject` writes the open project as a compressed zap file (`Project.Archive` with
`ProjectArchivationMode.Compressed`) into an archive folder outside the project folder;
`PruneArchives` keeps the newest full version and the newest three checkpoints of a project and
deletes every older archive (operator's decision, 2026-10-15). Newest means by the time in the
name, never by the version alone: a later archive with a lower version is kept, and an archive
that is older by time but higher by version than a kept one of its kind is kept as well and
reported (`Warnings`), because time and version disagree and the operator has to look. Neither tool schedules itself: the agent or the BetterTIA Editor
calls them (before the first change of a session, after a series of accepted changes, at the end
of the day), and the operator confirms the version number - the tool never invents one.

| Name                                       | Kind      | Meaning                                                            |
| ------------------------------------------ | --------- | ------------------------------------------------------------------ |
| `<project>_2026-10-15_1430_V2.3.0.zap21`   | `full`    | patch 0: the tool declared working and tested; the version lives in the archive name only |
| `<project>_2026-10-15_1430_V2.2.1.zap21`   | `interim` | a checkpoint on the way to the next full version; the patch counts up |

The time comes first, the version last; the kind follows from the patch, so the tool takes the
version only. Rules (`ArchiveRules`, covered by `Test12Archive`): the version is `V<major>.<minor>.<patch>`;
an existing file is never overwritten; a project with unsaved changes is refused unless
`saveFirst=true` (TIA Portal archives the saved state); after the call the file must exist and be
larger than zero bytes, otherwise the call fails and names the files written in the last minutes.
`PruneArchives` considers only files whose name matches the pattern exactly and belongs to the
named project, lists what would go by default, and deletes only with `dryRun=false` and
`delete=true`; every deletion is in the audit file. Archives of customer
projects stay on the machine - no path to them belongs into this repository.

Archiving a large project takes minutes; the MCP call returns when TIA Portal has written the
file (a client that backgrounds long calls still gets the result). Not verified against a running
TIA Portal: whether `Archive` accepts the file name with its extension, as the Openness
documentation shows, and whether a modified project is refused by TIA Portal itself.

## Import safeguards (round 5, unreleased)

- __Stable content hash.__ `ContentHash` format `xml` is computed over a normalized export
  (`ContentHash.NormalizeXml`): the `DocumentInfo` header (Created, ExportSetting, InstalledProducts)
  and the elements `Created`, `ModifiedDate`, `ParameterModified`, `InterfaceModifiedDate`,
  `CodeModifiedDate`, `StructureModified` (an explicit list in `ContentHash.Volatile`, no substring
  match, attributes are never dropped: `AccessModifier` is real content) are dropped, indentation is
  dropped, line ends are LF. Two exports of an
  unchanged block therefore give the same hash, and so does the export `ImportXmlBlock` compares
  against right before the write. Code, interface and network texts stay in the hash. The names were
  taken from the SimaticML format, not from a V21 export in this repo: if a hash still differs
  between two exports, diff the files and add the element to `ContentHash.Volatile`. Hashes made by
  an earlier build do not match (the format name is still `xml`): export again. The `documents`
  format is unchanged.
- __Reason of a failed write.__ A tool error ends with `errorDetail: ["outer", "inner", ...]`
  (`ErrorDetail.Append`): every message of the exception chain, without repeats. `ImportXmlBlock`
  and `ImportXmlType` no longer return a bare "Failed importing" when Openness throws, and
  `ImportFromDocuments` adds the state and messages of `DocumentImportResult`.
  `ImportBlocksFromDocuments` and the source imports list the reason per file in
  `Meta.errorDetail` and `Failures`.
- __HMI text lists.__ `ExportHmiTextLists` takes `dryRun` (false by default, so nothing changes for
  existing callers) and both text list tools refuse a folder that is not absolute. The dry run of
  `ImportHmiTextLists` names the text lists the device has now and says the import replaces lists
  of the same name; it does not read the file (its format is not verified).
- __Counts.__ `Test15ImportSafeguards` compares the README 'Read-only tools (N)' with the tools the
  server registers without `--allow-write` (66 now).

## Write safeguards (0.2.3.0)

Three checks every write runs through, modelled on Czarnak/tia-portal-mcp (MIT):

- __Name collisions right before the write.__ A new name is checked against every symbol of the
  CPU - tags, user constants, blocks, system blocks, technology objects, PLC data types - not
  only against the namespace of the renamed object (`RenameTags` compared with other tags only,
  `RenameObjects` with blocks, technology objects and types only, the upstream `RenameBlock` and
  `RenameType` with nothing). The message names what holds the name. Applied in `RenameTags`,
  `RenameObjects`, `RenameTechnologicalObject`, `RenameBlock`, `RenameType`, `UpdateTag` (new
  name), `CreateTag`, `CreateUserConstant`, `CreateFB`, `CreateInstanceDB`; a dry run reports the
  collision as well, because the check runs before the plan.
- __Content hash on the import paths.__ `ExportXmlBlock` returns `ContentHash`
  (`xml:sha256:<hex>` over the exported file), `ExportAsDocuments` and `ExportBlocksAsDocuments`
  return `documents:sha256:<hex>` over the `.s7dcl` and `.s7res` files (per block in `Items`).
  `ImportXmlBlock`, `ImportFromDocuments`, `SetNetworkText`, `ReplaceNetworkText` and
  `RenameMembers` take `expectedContentHash`: right before the write the Writer exports the
  block (for `RenameMembers` the owner) again and refuses with `state_changed` when the hashes
  differ, when the block no longer exists, or when it is inconsistent now (TIA Portal exports no
  inconsistent block). Both sides are computed by the Writer over its own exports; a hash from
  another tool does not compare. The parameter is optional everywhere, for the callers that
  existed before; the BetterTIA Editor is meant to pass it always.
- __Audit.__ One JSON line per call of a write tool (every `[WriteTool]`, plus the `Import*` and
  `Save*` tools upstream registers unconditionally): time, tool, arguments with strings cut at
  200 characters (no block contents), `dryRun`, outcome and duration, written to
  `%LOCALAPPDATA%\BetterTIA\Writer\audit\writer-audit-<yyyy-MM>.jsonl` (or the directory in
  `TIAMCP_AUDIT_DIR`), append only. Refused and failed calls are recorded too. A record that
  cannot be written is logged and does not fail the call.

Verified without TIA Portal: `ContentHash` and the audit record (`Test11Safeguards`), build,
registration. Not verified against a running TIA Portal: whether two exports of an unchanged
block are byte-identical (the hash assumes it; if TIA Portal writes a timestamp into an export,
every comparison fails and the hash is useless - the first live test must check this), the
system block enumeration, and the cost of `CpuNames` on a large PLC (it reads every tag, block
and type once per rename).

## Hardware and network (0.2.2.0)

Carried over from the BetterTIA Reader (its `network_write`, modelled on Czarnak/tia-portal-mcp, MIT),
so the Writer stays the only tool that changes a project; the Reader keeps the catalog search
(`search_equipment_catalog`) and the hardware read (`read_hardware_config`). Every tool defaults to
`dryRun=true` and runs in one transaction, so a refused setting rolls the earlier ones of the same call back.

| Tool                                             | What it does                                                                                      |
| ------------------------------------------------ | ------------------------------------------------------------------------------------------------- |
| `AddDevice`                                      | device from a catalog `typeIdentifier` (`Devices.Create` / `CreateWithItem`); the real run returns the nodes with their `NodeId` |
| `ConfigureNode`                                  | IP address, subnet mask, PROFINET name, subnet (by `SubnetId`) and IO system (by number) of exactly one node, read back and verified |
| `CreateSubnet` / `UpdateSubnet` / `DeleteSubnet` | Ethernet and PROFIBUS subnets by `SubnetId`; delete disconnects the nodes and deletes no device   |

Selectors are exact: a device by its station (root) name, a node by the `NodeId` a previous read
reported, a subnet by its `SubnetId` attribute, an IO system by its number on the connected subnet.
Zero or several matches fail; nothing falls back to the first match or to a name. A PROFINET name on
a node that auto-generates it first sets `PnDeviceNameAutoGeneration=false` (the attribute is read-only
while it is true, seen live upstream). A node already connected to another subnet is disconnected
before `ConnectToSubnet` (upstream saw "already connected" otherwise).

Fail-safe hardware is told by `Failsafe_*` attributes on a device item (its F-parameters). On a node
whose interface item, or an item above it, carries them only the IP address and the subnet mask may be
set (operator's decision, 2026-10-15: they touch no F-parameter); a PROFINET name, subnet or IO system
there is refused, and a created device that carries F-parameters is deleted again and refused: safety
hardware stays with the operator. F-modules elsewhere in the station only produce a warning. There is
no `allowFailsafe` for hardware.

Verified without TIA Portal: build, the input rules in `HardwareRules` (`Test10Hardware`), tool
registration. The Openness members used (`Node.ConnectToSubnet` / `DisconnectFromSubnet`,
`IoConnector.ConnectToIoSystem`, `Devices.CreateWithItem`, `Subnets.Create`, `Subnet.IoSystems`) were
checked against the V21 assemblies. Not verified against a running TIA Portal: everything else - in
particular the `PnDeviceNameAutoGeneration` sequence, the `Failsafe_` detection on real modules, and
whether `Node.Name` and the attributes read back the way the result expects.

## WinCC Unified (0.2.1.0)

Tools for the HMI software of a Unified device (`softwarePath` names the HMI software, not a PLC).
All of them use setters; every write tool defaults to `dryRun=true`.

| Tool                     | What it does                                                                                 |
| ------------------------ | -------------------------------------------------------------------------------------------- |
| `GetHmiTags`             | tags with table, connection, PLC tag, address; `unbound` = connection but no PLC tag/address |
| `SetHmiTagPlcTags`       | `hmiTag=plcPath` pairs; with `plcSoftwarePath` the start of each path is checked             |
| `RenameHmiTags`          | batch rename with swap; lists tag dynamizations and script lines that use the old names      |
| `RenameHmiScreen`        | renames a screen; lists script lines that hold its name as a string                          |
| `RenameHmiScreens`       | 0.2.1.1: batch with swap in one walk over the screens; `rewriteScripts` fixes the script lines |
| `ReplaceInHmiScripts`    | `find=replace` pairs in one pass over event handlers and script dynamizations                |
| `SetHmiItemAttribute`    | one attribute of a screen item or screen: name, text (one language), graphic, ...            |
| `SetHmiDynamizationTag`  | the tag of one tag dynamization                                                              |
| `CompileHmi`             | compiles the device (the HMI software offers no compiler itself)                             |

`RenameMembers` takes `hmiSoftwarePath`: the dry run then lists the HMI tags whose PLC path passes
a renamed member (`HmiDependents`) as ready-made assignments for `SetHmiTagPlcTags`. Seen live:
those tags are left with an empty PLC tag after the import, so the list has to be taken before.

Screens are walked through `IEngineeringObject` (compositions `Screens`, `ScreenGroups`,
`ScreenItems`, `Dynamizations`, `EventHandlers`, `PropertyEventHandlers`). Not covered: script
modules, and dynamizations on the parts of an item (button content, text part).

None of this was run against a TIA Portal when written. Open in particular: whether TIA Portal
follows an HMI tag rename in tag dynamizations by itself, the notation it expects for `PlcTag`,
and which object compiles a Unified device.

## What an import leaves inconsistent

An import replaces the whole block, and TIA Portal can mark its instance DB and its callers
inconsistent even when only a network comment changed (seen live: yes for one FB called from an OB,
no for another FB and an FC). So `SetNetworkText` and `ReplaceNetworkText` list, from the cross
references, the instance DBs of the block and what uses the block or those DBs (`Dependents`,
fail-safe ones in `FailsafeDependents`, which gate the real run like in `RenameMembers`). After a
real run every export -> edit -> import tool also returns `InconsistentAfter`: the blocks that are
inconsistent now and were not before - the fact, next to the prediction. `CompileBlock` reports the
other inconsistent blocks of the PLC as well, not only the ones it compiled.

## Smaller responses

`RenameTags`, `RenameObjects` and `RenameMembers` take `summaryOnly=true`: the response then holds the
counts, warnings, dependents and only the items that touch the safety program (for `RenameMembers` a
change count per object and network), and the complete result is written as JSON to
`%TEMP%\tiamcp-report-<tool>-<timestamp>.json`, whose path is returned as `ReportPath`.

## Fail-safe blocks

A block counts as fail-safe when its programming language is one of the `F_...` languages or when
a safety runtime group names it (F-OB, main safety block, its instance DB, the information DB).
The second rule exists because a know-how protected F-OB was not recognised by its language.

## Batch renames

`RenameTags` and `RenameObjects` take `currentName=newName` pairs. `BatchRename.Plan` orders the
setter calls: an object whose new name is still held by another object of the batch is parked
under a temporary name first, so swaps, rotations and chains work. A name taken by an object
outside the batch is rejected before anything is renamed.

Openness has no 'safety tag' attribute. The dry run therefore reads the cross references of every
object and of its members (they hang below `SourceObject.Children`; 0.2.0.2 read the top level only
and missed every use of a DB member) and lists the fail-safe blocks found there, in either
direction (`UsedByFailsafe`); `UserCount` counts `UsedBy` references only; such objects, and fail-safe
blocks themselves, are renamed only with `allowFailsafe=true`. When the cross references cannot be
read the use is reported as `unknown` and treated the same way.

Not done: renaming hardware (devices, device items). Whether the PROFINET device name follows the
device name depends on per-interface settings that could not be checked without a running TIA
Portal, and a changed PROFINET name takes the device off the bus until it is assigned again.

## Export, edit, import

Openness has no setter for network titles, network comments and member names. These tools export
the block (or, for `RenameMembers`, every block and PLC data type of the PLC) as SimaticML into a
temp directory, edit the XML (`Siemens/SimaticMl.cs`) and import it back with `Override`.

- `dryRun` is true by default: the call returns the objects that would be imported and every change
  (old text, new text, network) and imports nothing.
- Know-how protected owners are rejected. Know-how protected and inconsistent blocks cannot be
  exported; `RenameMembers` lists them under `NotScanned` - references inside them are not seen.
- Fail-safe blocks are reported with a warning and only imported with `allowFailsafe=true`.
- `RenameMembers` renames a reference only when its access path resolves, declaration by
  declaration, to the renamed member (through DBs, instance DBs, multi-instances, PLC data types,
  arrays and PLC tags of a PLC data type). What mentions an old name but cannot be resolved is
  returned under `Warnings`, never guessed.
- Several renames in one call are applied together, so a swap (`A=B; B=A`) works.
- A changed interface makes more blocks inconsistent than the ones that are edited: every data block
  built from the owner (instance DBs, DBs and types with a member of its type) and every block that
  reads one of those or calls the owner - also when it reads a member that was not renamed.
  `RenameMembers` lists them as `Dependents`; fail-safe blocks among them (`FailsafeDependents`,
  which also holds fail-safe blocks that could not be exported) make the real run need
  `allowFailsafe=true`, because the safety program then has to be compiled again. Found live with
  0.2.0.2, which reported nothing while an F-FB reading another member of the instance DB turned
  inconsistent.
- Not updated by `RenameMembers`: HMI tags, watch and force tables, technology object parameters,
  traces. Start values kept in other DBs for a renamed member, and its current values in the PLC,
  may be reset - back them up first.

## Verified / not verified

Verified without TIA Portal: build, `Test7ToolRegistration`, `Test8SourceFileEncoding` and
`Test9SimaticMl` (43 tests); the member rename additionally as an in-memory dry run on real V21 exports, where
its reference counts matched an independent count.

Seen working against TIA Portal V21 in a project with Safety and WinCC Unified (reported by the
session using it): reading a tag table with `/` in its name (0.2.0.1); the `GetProject` fix,
`RenameObjects` on several blocks including a GRAPH FB and instance DBs, its collision check, and
`CompileBlock` on single blocks and on a group (0.2.0.2).

Not verified against a running TIA Portal: everything else - `RenameTags`, the tag comment tools,
the network text tools, `RenameMembers`, and above all a positive case of `UsedByFailsafe` (an
object that a fail-safe block really uses). In particular whether
`Import(Override)` accepts every edited block, how instance DBs and start values react to a renamed
member, and import of fail-safe blocks.

## Running the tests that need no TIA Portal

```powershell
dotnet test tests/TiaMcpServer.Test/TiaMcpServer.Test.csproj -c Release --filter "FullyQualifiedName~Test7ToolRegistration|FullyQualifiedName~Test8SourceFileEncoding|FullyQualifiedName~Test9SimaticMl|FullyQualifiedName~Test10Hardware|FullyQualifiedName~Test11Safeguards|FullyQualifiedName~Test12Archive|FullyQualifiedName~Test13HmiSpecs|FullyQualifiedName~Test14HmiScreenSpecs|FullyQualifiedName~Test15"
```

Do not run the unfiltered suite on a machine where a real project is open: the other test classes
connect to TIA Portal.

## Building while the server is in use

`bin\Release\net48\` may be the running MCP server. Build and test with `-c Debug`, then copy
`bin\Debug\net48\` to `dist\<version>\` (git-ignored locally) and point the MCP configuration
there. A Release build would overwrite, or fail on, the files of the running server.

## Edits to upstream files

- `Siemens/Portal.Tags.cs`: `GetTagTable` / `GetTag` / `GetWatchTable` fall back to whole-name
  matching; `RenameTagTable`, `UpdateTag` and `RenameWatchTable` accept a new name with `/`.
- `ModelContextProtocol/Helper.cs`: `GetAttributeList` reports non-serializable values as text.
- `Siemens/Portal.Blocks.cs`: `EnsureValidName(name, allowSlash)`.
- `ModelContextProtocol/McpServer.Tags.cs`: `RenameTagTable` / `UpdateTag` report the new path read
  back from the object instead of splitting the old path.
- `ModelContextProtocol/McpPrompts.cs`: class made `partial`.
- `tests/TiaMcpServer.Test/Test7ToolRegistration.cs`: registers `Engineering.Resolver`, without
  which the `BuildTools` tests fail with "Siemens.Engineering.Step7 not found".
- `Siemens/Portal.Blocks.cs`, `Siemens/Portal.Types.cs`, `Siemens/Portal.Tags.cs`: `RenameBlock`, `CreateFB`,
  `CreateInstanceDB`, `RenameType`, `CreateTag`, `UpdateTag`, `CreateUserConstant` call
  `EnsureCpuNameFree` (0.2.3.0).
- `ModelContextProtocol/McpServer.Blocks.cs`, `McpServer.Documents.cs`, `Responses.cs`: `ContentHash` on the
  XML and document exports, `expectedContentHash` on `ImportXmlBlock` and `ImportFromDocuments` (0.2.3.0).
- `Program.cs`: the `WriteAudit` call-tool filter and the tracking of the audited tools (0.2.3.0).
- `TiaMcpServer.csproj`: `AssemblyVersion` 0.2.6.0, so `--doctor` tells the fork from the original.
- `Siemens/Software/Portal.Software.Core.cs`, `ModelContextProtocol/Software/McpServer.Software.Core.cs`, `Responses.cs`:
  `CompileSoftware` throws with the cause instead of returning null, reports the safety program and the blocks still
  inconsistent afterwards; Openness V21 has no "rebuild all"; refuses a compile that covers the safety program
  without `allowFailsafe` (round 7).
- `Siemens/Portal.cs`: `InTransactionNow`, so a batch can stop at the first TIA Portal error inside a transaction (round 7).
- `Siemens/Portal.Documents.cs`, `Siemens/Portal.Sources.cs`, `ModelContextProtocol/McpServer.Documents.cs`:
  `ExportBlocksAsDocuments` hands back the blocks it did not export; nothing exported is an error (round 7).
- `Siemens/Portal.Documents.cs`, `Siemens/Portal.Sources.cs`: with `preservePath` the documents of `ExportBlocksAsDocuments` go
  below the user groups without `Program blocks` (the Reader layout below `<PLC>\Blocks`), `ExportPlcAsDocuments` puts them
  below `Blocks`; `McpServer.Software.Core.cs`: a failed compile reports the deepest compiler message per branch (round 8).
