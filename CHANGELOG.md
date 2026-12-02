# Change Log

## [Unreleased]

### Round 9: F-signature notice on compile

- `CompileBlock` / `CompileSoftware` on a PLC with a safety program read the collective
  F-signature (`SafetyAdministration.ProgramSignatures`, `CollectiveOfflineSignature`) before and
  after the compile. The message starts with `F-PROGRAM COMPILED - F-signature changed: 0x... -> 0x...`
  or `F-signature unchanged (0x...)`; when a signature cannot be read, `F-PROGRAM MAY HAVE BEEN
  COMPILED` with the compiled blocks fail-safe blocks use - unless the safety program is
  password-protected and the session is not logged on (`F-program presumably not compiled`).
  Also when the compile fails or throws, or reading its result throws. Field `failsafe`: `compiled`
  (`true`, `false` or `"maybe"`), `signatureBefore`, `signatureAfter` (left out when not read),
  `usedBy`, `message`; absent without a safety program. Nothing is refused or compiled additionally; the `CompileSoftware`
  gate (`allowFailsafe`) and the fail-safe block refusal of `CompileBlock` are unchanged.

### Round 8: compiler messages, document export layout

- `CompileBlock` / `CompileSoftware`: a failed compile reports the compiler messages as
  `parent > child: description` - the deepest error of each branch of the `CompilerResultMessage`
  tree, so the network and cause below a generic "Block could not be compiled." are not dropped;
  with no message marked Error, every message text. Error and warning counts in the text.
- `CompileBlock`: after a failed compile (or a compile that throws) it names the compiled blocks,
  and the instance DBs of compiled FBs, that fail-safe blocks use (cross references, as the
  `CompileSoftware` safety gate). TIA Portal compiles those only together with the safety program
  and otherwise answers only "Block could not be compiled." or "permission to modify the safety
  program is missing". Nothing more is compiled and nothing is bypassed.
- `ExportBlocksAsDocuments` with `preservePath: true` writes the user groups below `exportPath`
  without the `Program blocks` system folder, as `ExportAsDocuments` already did. Exporting to
  `<exportRoot>\<project>\<yyyyMMdd-HHmmss>\<PLC>\Blocks` gives the layout of the Reader's
  `export_to_folder`, which the BetterTIA Editor reads (no `manifest.jsonl`; the Editor walks the
  folder). `ExportPlcAsDocuments` puts the block documents below `<exportPath>\Blocks`. The XML
  block exports keep `Program blocks/<groups>`.
- No personal name in user-facing messages: "the operator".

### Round 12: alarm control columns

- `SetHmiItemAttribute` (and the dotted paths of `CreateHmiScreenItems` / `SetHmiItemDynamization`)
  reach a list entry by its position: `AlarmView.Columns[0].Width`, `AlarmView.Columns[2].Visible`,
  `AlarmView.Columns[0].Header.Text` (multilingual, with `culture`). Openness V21 exposes the
  columns of an alarm control as `HmiAlarmControl.AlarmView` (`HmiDataGridViewPart`) `.Columns`
  (`HmiDataGridColumnPartBaseComposition`: indexer, `Find(name)`, no `Create`) of
  `HmiAlarmColumnPart` (`Name`, `Width`, `MinimumWidth`, `MaximumWidth`, `Visible`, `AlarmBlock`,
  `SortOrder`, `SortDirection`, `Header.Text`, ...); `AlarmView.Columns.<name>.Width` already
  worked through `Find`. A position past the end lists the columns with their names. Columns
  cannot be added or removed through Openness. Not verified against TIA Portal.

### Round 7: compile recovery, HMI batches and texts, silent zeros

- `CompileSoftware` (no rebuild in Openness): Openness V21 offers only the parameterless
  `ICompilable.Compile()` - no "rebuild all" and no compile option (checked against the V21
  PublicAPI). The tool stays the recovery when `CompileBlock` leaves blocks inconsistent and now
  lists the blocks still inconsistent afterwards (`stillInconsistent`), which then need
  Compile > Software (rebuild all) in TIA Portal by hand.
- `CompileSoftware` reports the safety program before compiling: `safetyProgram`, and the fail-safe
  blocks inconsistent before the compile (`failsafeInconsistent`) - what the compile compiles of the
  safety program, changing its signature; without a login or `password` the message says that TIA
  Portal needs the safety password. Nothing is bypassed. A failed safety login, a wrong path or a
  compile that throws is reported with its cause instead of the generic "Failed compiling software".
- `CompileSoftware` refuses, compiling nothing, when it would compile the safety program - fail-safe
  blocks inconsistent, or inconsistent blocks that fail-safe blocks use - unless `allowFailsafe=true`
  (given only after the operator confirmed the listed blocks by name), like `CompileBlock`.
- Unified texts: plain text is converted to `<body><p>...</p></body>` with line breaks as `<br/>`
  (TIA Portal refuses plain text and a second `<p>`) in `CreateHmiScreenItems` (`text`) and
  `SetHmiItemAttribute` (multilingual attributes); alarm event texts get the same line breaks.
  A `<br/>` (`<br>`, `<br />`) in plain text is a line break, not a literal; the empty text stays
  empty (clears the text, as before).
  Markup is left alone but checked: not well-formed, or not exactly one `<p>` in `<body>`, is
  refused already in the dry run.
- `CreateHmiScreenItems`: a TIA Portal error on one item inside the transaction no longer ends in
  the opaque "Commit of a Transaction is not allowed after an exception"; the call fails with the
  item name, its type and the cause, says that the whole batch was rolled back, and lists the items
  refused before writing. The dry run reports the text as it will be written.
- `ExportBlocksAsDocuments`: when blocks match, none is exported and TIA Portal refused at least one
  (in online mode it refuses every one) the call fails with the causes and a hint to go offline, instead of a success
  with 0 blocks; blocks not exported are named as a warning (inconsistent ones only ever as a warning,
  since the Editor compiles such a block and exports again); a `regexName`
  that matches nothing says so as a warning. `ExportPlcAsDocuments` lists blocks not exported under
  `skipped`.

### OpenProject keeps unsaved work

- Fix: `OpenProject` / `OpenTiaProject` closed the open project without saving and reopened it from disk, even for the same path, silently discarding unsaved changes (e.g. an Editor upload). The same path now stays open ("already open"), a different project with unsaved changes is refused, and only an unmodified different one is closed and replaced. `CloseProject` is unchanged (explicit, "Save first").

### Documents content hash

- Fix: `ExportBlocksAsDocuments` with `preservePath` returned the same `contentHash` for every block: it hashed
  `<exportPath>\<group>\` while the files are written under `<exportPath>\Program blocks\<group>\`, so
  both files were missing. Export and hash now share one directory helper, and a documents hash over
  no existing file is no longer produced (`contentHash` is omitted; a comparison against it fails with `state_changed`).
- Fix: `ExportXmlBlock` with `preservePath` hashed `<exportPath>\\<group>\\Name.xml` instead of the file under the system root group and failed with FileNotFoundException after writing the export; export and hash now use one path helper.

### Executable renamed

- The host is now `BtiaWriter.exe` (+ `BtiaWriter.exe.config`, `AssemblyName` only; `RootNamespace` stays `TiaMcpServer`).
  Update the `command` path in MCP client configs.

### Round 6: HMI performance, errors, Formula

- `DeleteHmiTags` takes `checkUsages` (default `true`, unchanged). `false` skips the walk over all
  screens and items (minutes on a big project, TIA Portal stays busy), checks alarms only and
  warns that usages on screens were not checked.
- `UpdateHmiTag`: a refused write names the property and value and carries the `errorDetail`
  chain; `DataType` / `HmiDataType` on a tag with a connection is refused in the dry run too
  (TIA Portal allows it for internal tags only).
- `SetHmiItemDynamization` / `CreateHmiScreenItems`: a tag dynamization takes `formula` (turns
  the value converter formula on) and `formulaSelected` (explicit on/off).
- Fix: the formula option is selected before the expression is set; TIA Portal refused the
  expression while the option was still off ("the Formula option is deactivated").

### Added (ANet fork, 0.2.7.0)

- __Every WinCC Unified item class__ in `CreateHmiScreenItems`: the type is the Openness class
  without its `Hmi` prefix, read from the Openness assembly (Label - a text with `BackColor` -,
  ScreenWindow, GraphicView, AlarmControl, AlarmLineControl, WebControl, TrendControl, Bar, Slider,
  Gauge, Clock, ToggleSwitch, Line, Ellipse, ...), and `Faceplate` with `faceplateType`.
- __Dotted property paths__ (`Font.Size`, `Font.Weight`, `Font.Name`, `Interface.<entry>.Value`)
  in `properties` and `dynamizations` of `CreateHmiScreenItems` and in `SetHmiItemAttribute`.
- __Script dynamizations__: a dynamization is a tag name or an object - `tag` (with `indirect` or
  `resourceList`) or `script` (with `trigger`). Scripts of dynamizations and events are syntax
  checked after they are written and the result is reported.
- `SetHmiItemDynamization` (dynamize one property of an existing item), `ExportHmiTextLists` and
  `ImportHmiTextLists` (Openness has no Create for text lists), `SetHmiRuntimeSetting` (e.g.
  `StartScreen`).
- `CreateHmiScreen` takes event scripts and creates missing screen groups; `UpdateHmiTag` takes
  further properties as `Name=Value;...` (initial value, linear scaling, start and end values).

### Changed (ANet fork, import safeguards)

- `expectedContentHash` is computed over a normalized export (no `Created` and other time stamps),
  so two exports of an unchanged block give the same hash; hashes from earlier builds must be
  fetched again.
- A failed import reports the whole exception chain and Openness' import messages
  (`errorDetail`) instead of "Failed importing ...".
- `ExportHmiTextLists` takes `dryRun`; both text list tools refuse a relative folder;
  the dry run of `ImportHmiTextLists` says what the import replaces.

### Fixed (ANet fork, 0.2.7.0)

- `SetHmiItemAttribute` converts a colour from `#RRGGBB` (it failed on `System.Drawing.Color`).

### Added (ANet fork, 0.2.6.0)

- __WinCC Unified screens and screen items__: `CreateHmiScreen` (empty screen at the root or in a
  screen group, optional size), `DeleteHmiScreen` (lists the script lines of other screens that
  name it), `CreateHmiScreenItems` (buttons, IO fields, texts, rectangles and circles from a JSON
  array: geometry, text, properties by Openness name, tag dynamizations, event scripts; every
  item checked against the Openness type before anything is created) and `DeleteHmiScreenItems`.
  Fail closed per item, `dryRun` by default - see ANET.md. Openness V21 offers no copy of a screen
  and no template.

### Changed (ANet fork, 0.2.5.2)

- `PruneArchives` orders archives by the time in the name, the version only breaks a tie; an
  archive older by time but higher by version than a kept one is kept and reported. Tool title
  reads "Delete old project archives". README: tool counts and the fork's rename and text tools
  listed by name.

### Added (ANet fork, 0.2.5.0)

- __WinCC Unified tag tables, tags and alarms__: `CreateHmiTagTable`, `RenameHmiTagTable`,
  `DeleteHmiTagTable`, `CreateHmiTags` (batch, bound or internal), `UpdateHmiTag`,
  `DeleteHmiTags`, `CreateHmiAlarms` (batch, discrete or analog), `UpdateHmiAlarm`,
  `DeleteHmiAlarms`. Fail closed per item, `dryRun` by default - see ANET.md.

### Added (ANet fork, 0.2.4.0)

- __Project archives__: `ArchiveProject` (compressed zap file named
  `<project>_<yyyy-MM-dd_HHmm>_V<x.y.z>.zapXX`; patch 0 is a full version, otherwise a checkpoint; the
  operator confirms the version) and `PruneArchives` (keeps the newest full version and the newest
  three checkpoints) - see ANET.md.

### Added (ANet fork, 0.2.3.0)

- __Name collisions checked right before the write__ against every symbol of the CPU (tags,
  constants, blocks, system blocks, technology objects, types) in the rename and create tools;
  the message names what holds the name.
- __Content hash__: `ExportXmlBlock`, `ExportAsDocuments` and `ExportBlocksAsDocuments` return
  `ContentHash`; `ImportXmlBlock`, `ImportFromDocuments`, `SetNetworkText`, `ReplaceNetworkText`
  and `RenameMembers` take `expectedContentHash` and refuse with `state_changed` when the block
  changed since the export.
- __Audit__: one JSON line per write tool call in `%LOCALAPPDATA%\BetterTIA\Writer\audit\`
  (or `TIAMCP_AUDIT_DIR`), append only - see ANET.md.

### Added (ANet fork, 0.2.2.0)

- __Hardware and network writes__: `AddDevice` (device from a catalog type identifier), `ConfigureNode`
  (IP address, subnet mask, PROFINET name, subnet and IO system of exactly one node, read back and
  verified), `CreateSubnet`, `UpdateSubnet`, `DeleteSubnet`. Exact selectors (`NodeId`, `SubnetId`,
  IO system number), `dryRun` by default; on fail-safe hardware only the IP address and the subnet
  mask may be set - see ANET.md.

### Added (ANet fork, branch `anet`, 0.2.0.1)

- __Group and technology object renames__: `RenameBlockGroup`, `RenameTypeGroup`, `RenameTagTableGroup`,
  `RenameTechnologicalObject` (setter `Name`, sibling collision rejected).
- __Network titles and comments__: `SetNetworkText`, `ReplaceNetworkText` (export, edit the SimaticML,
  import; `dryRun` defaults to true).
- __Member rename__: `RenameMembers` for block interface, DB and PLC data type members including the
  references in all blocks (export of every block and type, type-resolved edit, import; `dryRun`
  defaults to true; fail-safe blocks need `allowFailsafe`).
- __Tag tables with `/` in their name__ are found by every tool that takes a tag table or tag path,
  and `RenameTagTable` / `UpdateTag` accept such a name.
- Details, limits and what is not verified against a running TIA Portal: [ANET.md](ANET.md).

### Added (ANet fork, 0.2.0.2)

- __Batch renames with swap__: `RenameTags` (PLC tags by name across all tables) and `RenameObjects`
  (blocks, technology objects, PLC data types). One transaction, temporary names handled internally,
  `dryRun` by default, fail-safe use reported from the cross references and gated by `allowFailsafe`.
- __Tag comments__: `SetTagComment`, `ReplaceTagComments`.
- __`ReplaceNetworkText`__ takes `find=replace` pairs applied in one pass (breaking: replaces the
  `find` / `replace` parameters) and a `scope` of `networks` or `all` (block title and comment,
  GRAPH step titles, transition and sequence comments).
- __`CompileBlock`__: compile one block or one block group; fail-safe blocks are refused.
- __`RenameWatchTableGroup`__, and watch tables with `/` in their name are found.
- Export -> edit -> import tools state in their message when objects could not be exported and were
  therefore not checked for references.

### Changed (ANet fork, 0.2.1.2)

- The walk over the screens asks `GetCompositionInfos` before `GetComposition`: a composition name
  the object does not have ended in an exception, four per screen item (minutes on a larger project).

### Added (ANet fork, 0.2.1.1)

- __`RenameHmiScreens`__: batch rename of screens with swap and one walk over the screens (a walk
  took minutes on a larger project); `rewriteScripts` also writes the new names
  into the script lines that hold an old name as a string.

### Added (ANet fork, 0.2.1.0)

- __WinCC Unified tools__: `GetHmiTags`, `SetHmiTagPlcTags`, `RenameHmiTags`, `RenameHmiScreen`,
  `ReplaceInHmiScripts`, `SetHmiItemAttribute`, `SetHmiDynamizationTag`, `CompileHmi` - see ANET.md.
- __`RenameMembers`__ takes `hmiSoftwarePath` and then lists the HMI tags that lose their PLC tag
  through the rename (`HmiDependents`), as assignments for `SetHmiTagPlcTags`.

### Changed (ANet fork, 0.2.0.7)

- __Network text tools list their dependents__: an import can leave the instance DB and the callers of
  the block inconsistent even for a comment-only change. `SetNetworkText` / `ReplaceNetworkText` now
  return them (`Dependents`, `FailsafeDependents`) from the cross references and need `allowFailsafe`
  when a fail-safe block is among them.
- __`InconsistentAfter`__ on every export -> edit -> import tool: the blocks that became inconsistent
  through the real run.
- __`CompileBlock`__ also names the other inconsistent blocks of the PLC.

### Added (ANet fork, 0.2.0.6)

- __`summaryOnly`__ on `RenameTags`, `RenameObjects` and `RenameMembers`: a short response, the complete
  result as a JSON file in the temp directory (`ReportPath`).
- __`GetTechnologicalObjects`__ returns name, number, type and version; all attributes only with
  `attributes=true`.

### Fixed (ANet fork, 0.2.0.6)

- A know-how protected F-OB was not recognised as fail-safe (its language is not an `F_...` one), so it
  was missing from `FailsafeDependents`. Blocks named by the safety runtime groups now count as
  fail-safe too.

### Fixed (ANet fork, 0.2.0.5)

- __`RenameMembers` did not show its effect on the safety program__: it only looked at the blocks it
  imports. A changed interface also turns every block inconsistent that reads a data block built from
  the owner, even through a member that was not renamed - a fail-safe block among them means the
  safety program must be compiled again. Such blocks are now listed (`Dependents`,
  `FailsafeDependents`), warned about in the message, and the real run needs `allowFailsafe`.

### Added (ANet fork, 0.2.0.5)

- __`GetTechnologicalObjects`__: name, data block number and attributes of the technology objects.

### Changed (ANet fork, 0.2.0.4)

- __`CompileBlock`__ reads `IsConsistent` of the compiled blocks afterwards and names those that are
  still inconsistent. Seen live: the compiler reported success with no errors for a caller of
  renamed technology objects, yet the block stayed inconsistent until the whole software was compiled.

### Fixed (ANet fork, 0.2.0.3)

- __`RenameTags` / `RenameObjects`__: the fail-safe check read only the top level of the cross
  references and so missed every use of a DB or technology object member; it now walks the members
  too. `UserCount` counts `UsedBy` references instead of references in both directions.

### Fixed (ANet fork, 0.2.0.2)

- __`GetProject`__ failed with the SDK's generic error on projects whose attributes hold Openness
  objects; such values are now reported as text. Not yet confirmed against the project it was seen on.

### Changed

- __`Portal` partial classes consolidated__: the 18 `Portal.*.cs` files are now `Portal.cs`,
  `Portal.Blocks.cs`, `Portal.Types.cs`, `Portal.Tags.cs` and `Portal.Devices.cs`, plus two folders:
  `Siemens/Documents/` (`Portal.Documents.*.cs`, six files) and `Siemens/Software/`
  (`Portal.Software.*.cs`, seven files). Members were moved verbatim; no signature, visibility or
  behaviour changes. The class-level notes of the retired files are kept as comments above their
  former sections.

- __`McpServer` partial classes follow the same layout__: the ten `McpServer.*.cs` partials are now
  `McpServer.cs`, `McpServer.Devices.cs`, `McpServer.Blocks.cs`, `McpServer.Types.cs` and
  `McpServer.Tags.cs`, plus `ModelContextProtocol/Documents/` (`McpServer.Documents.*.cs`) and
  `ModelContextProtocol/Software/` (`McpServer.Software.*.cs`). Tool names, attributes and behaviour are
  unchanged.
- __Document and source methods regrouped__: `Portal` and `McpServer` now have `Portal.Documents.cs` /
  `McpServer.Documents.cs` (the `...AsDocuments` exports and the `...FromDocuments` imports) and
  `Portal.Sources.cs` / `McpServer.Sources.cs` (every source file method, including `GetBlockSource` and
  `GetTypeSource`, which moved out of the Blocks/Types partials). The `Documents/` subfolders are gone.
  Members were moved verbatim.
- __`McpServerWrite` merged into `McpServer`__: the project-mutating tools now live in the matching
  `McpServer` partials (`McpServer.Blocks.cs`, `.Types.cs`, `.Tags.cs`, `Documents/McpServer.Documents.*.cs`),
  and the shared write plumbing (`Guarded`, `SaveHint`, response builders) in `McpServer.cs`. Tool
  names, attributes and behaviour are unchanged. The `--allow-write` gate is preserved: the 40 write tools
  carry the new `[WriteTool]` attribute and `Program.BuildTools` registers them only under
  `--allow-write`, so they stay out of `tools/list` as before. `WritePolicy.EnsureEnabled` still runs
  first in every write tool. The write-side `Join` helper is now `JoinPath` (it does not trim a
  trailing slash, unlike the preview `Join`). New tests: `Test7ToolRegistration`.
- __Breaking: XML tools renamed__. The tools and the `Portal` methods that read and write TIA Portal
  XML files now say so in their name: `ExportBlock` to `ExportXmlBlock`, `ExportBlocks` to
  `ExportXmlBlocks`, `ImportBlock` to `ImportXmlBlock`, `ExportType` to `ExportXmlType`, `ExportTypes` to
  `ExportXmlTypes` and `ImportType` to `ImportXmlType`. Parameters and results are unchanged. MCP clients,
  prompts and permission allow-lists that name the old tools must be updated. The prompts
  `ExportBlocks` and `ExportTypes` are renamed to `ExportXmlBlocks` and `ExportXmlTypes` as well.
  Likewise the source file exports follow the Export naming: `GenerateBlockSource` to
  `ExportSourceBlock`, `GenerateTypeSource` to `ExportSourceType` and `GenerateSources` to
  `ExportSources` (tools, prompts and `Portal` methods; `ImportSources` keeps its name; the
  tool title is now "Export sources"). `GenerateBlocksFromSource` is now
  `ImportExternalSource` (tool, prompt and `Portal` method; the Siemens API method of the same name is
  unaffected). It compiles a source that is already registered in the project; the name `ImportSourceBlocks`
  now belongs to the new folder import described under Added.
  The tag and watch table exports follow suit: `ExportTagTable` is now `ExportXmlTagTable` and
  `ExportWatchTable` is now `ExportXmlWatchTable` (tool, response type, `Portal` method and
  prompt).

### Added

- __Source file imports that mirror the exports__: `ImportSourceBlock`, `ImportSourceType`,
  `ImportSourceBlocks` and `ImportSourceTypes` (tools, prompts and `Portal` methods) complete the set next to
  the existing `ImportSources`, one to one with `ExportSourceBlock`, `ExportSourceType`,
  `ExportSourceBlocks`, `ExportSourceTypes` and `ExportSources`. The single-file tools take a target group and the
  file path, like `ImportXmlBlock` and `ImportXmlType`; the folder tools take a group, a folder, an optional
  `regexName` and `preservePath`, which reads the subfolders into the matching subgroups. All of them take
  `keepOnError`, return the same result as `ImportSources` and are `[WriteTool]`s. `ImportSources` now shares
  its walk with them; its behaviour is unchanged. New tests: `Test_495` to `Test_499` in `Test4Software`.
- __`ExportXmlTagTable` prompt__: a prompt template for exporting a PLC tag table to XML through the
  `ExportXmlTagTable` tool, next to the existing block and type export prompts. Likewise prompts for the source
  file tools: `ExportSourceBlock`, `ExportSourceType`, `ImportSources` and `ImportExternalSource`, plus the
  convenience prompts `ImportAllSources` and `ImportAllSourcesKeepOnError`. Every other tool now has a prompt
  of the same name as well (80 prompts, generated from the tool descriptions and parameter descriptions), so
  all 99 tools are reachable as prompts.

## [0.3.0] - 2026-09-11

Generate TIA Portal external source files - the format the compiler reads back - from blocks and
PLC data types. The read tool surface grows from 56 to 59.

### Added

- __`GenerateBlockSource`__: writes one program block as an external source file. The extension
  is dictated by the object, not chosen by the caller: `.db` for data blocks, `.awl` for STL
  blocks, `.scl` for SCL blocks. Openness throws on a mismatch, so the mapping is derived rather
  than passed in. Data blocks are recognised by type instead of by `ProgrammingLanguage`, because
  the DB family spans several language values (`DB`, `CPU_DB`, `F_DB`, `Motion_DB`) that all
  write `.db`.
- __`GenerateTypeSource`__: writes one PLC data type as a `*.udt` external source file. Unlike
  `GetTypeSource` and `ExportTypeAsDocuments` this needs no TIA Portal V21, and the result can be
  imported again.
- __`GenerateSources`__: the comfort function - writes every block and PLC data type of one PLC
  software into a folder tree that mirrors the project groups, `<exportPath>/Program blocks/...`
  and `<exportPath>/PLC data types/...`, one file per object. Accepts `regexName` to narrow the
  set. This is the compilable counterpart to `ExportPlcAsSourceTree`, which snapshots the same
  tree as source documents and XML.
- All three take `withDependencies`, which maps to `GenerateOptions.WithDependencies` and pulls
  every object the subject uses - called blocks, instance DBs, UDTs - into the same file, so it
  compiles on its own. Off by default, which keeps one object per file and therefore a tree that
  diffs cleanly.

### Notes

- Openness generates sources only from data blocks and STL or SCL blocks. LAD, FBD, GRAPH and the
  rest have no textual form: the single-object tools reject them with the reason and a pointer to
  `ExportBlock` or `ExportAsDocuments`, and `GenerateSources` reports them in `Skipped` rather
  than failing the whole run. Inconsistent and know-how protected objects are handled the same
  way.
- Openness treats an existing file at the target path as an error, not an overwrite. Every other
  exporter in this server overwrites, so the target file is deleted first and a second run
  succeeds instead of failing.
- Filesystem only: generating a source does not modify the project, so these tools are not gated
  behind `--allow-write`. They are marked destructive, like the `Export*` tools, because they
  overwrite files.
- New files: `Siemens/Portal.GenerateSource.cs` and
  `ModelContextProtocol/McpServer.GenerateSource.cs`, kept apart from the `*.Source.cs` pair,
  which deals in source documents and SimaticML rather than in compilable sources.

### Added (write side)

- __`ImportSources`__: the bulk-import counterpart to `GenerateSources`. Walks a folder tree of
  `.db`/`.awl`/`.scl`/`.udt` files and compiles each back into a block or PLC data type, placed
  into the group its folder path implies - the same layout `GenerateSources` writes. Requires
  `--allow-write`, since unlike the `Generate*` tools this mutates the project.
- Each file goes through the two Openness steps there is no shortcut around: register it as a
  scratch `PlcExternalSource` (reusing the existing `CreateExternalSourceFromFile`), call
  `PlcExternalSource.GenerateBlocksFromSource` - which returns a mix of `PlcBlock` and `PlcType`
  objects from a single file, since the source's own content decides what comes out - then
  delete the scratch source again (reusing `DeleteExternalSource`), regardless of outcome.
- `keepOnError` maps to `GenerateBlockOption.KeepOnError`: successfully generated objects from a
  file are kept even when others in the same file fail. Openness gives up per-object
  success/failure reporting in that mode, which is a limitation of the underlying API, not of
  this wrapper.
- A folder whose implied group does not exist in the project fails that one file (reported in
  `Failures`) rather than being created automatically; the group structure is expected to
  already exist, since these files were themselves generated from objects that lived in it.
- New files: `Siemens/Portal.ImportSources.cs` and
  `ModelContextProtocol/McpServerWrite.ImportSources.cs`. Reuses
  `GetPlcBlockGroupByPath`/`GetPlcTypeGroupByPath` and the private `StripSystemRootSegment`
  helper (`Portal.Documents.cs`) rather than re-deriving the same "does this folder name match
  the localized system root" logic a third time.

## [0.2.0] - 2026-09-10

Complete the PLC software area of the Openness API: tags, constants, watch and force tables,
external sources, cross references, and create/rename/delete/move for blocks and types. The tool
surface grows from 31 tools to 44 read tools plus 37 project-mutating tools.

### Added

- __Write mode__, opt-in through the new `--allow-write` command line argument. The 37
  project-mutating tools live in a separate `McpServerWrite` tool type that is only registered
  when the flag is present, so without it they are absent from `tools/list` rather than merely
  refused when called. `WritePolicy.EnsureEnabled` additionally guards every write tool at
  runtime, because these are `public static` methods that the test suite invokes directly and
  that path bypasses tool registration. Filesystem-only exports are deliberately not gated: they
  never modify the project. Both `GetState` and the `--doctor` report now show `AllowWrite`.
- __PLC tags and constants__: `GetTagTables`, `GetTagTableInfo`, `GetTags`, `GetTagInfo`,
  `GetConstants` (user and/or system) and `ExportTagTable`. Write side: `CreateTagTable`,
  `DeleteTagTable`, `RenameTagTable`, `CreateTagTableGroup`, `DeleteTagTableGroup`,
  `ImportTagTable`, `CreateTag`, `UpdateTag`, `DeleteTag`, `CreateUserConstant`,
  `UpdateUserConstant`, `DeleteUserConstant`.
- __Watch and force tables__: `GetWatchTables`, `GetWatchTableInfo` (including entries),
  `GetForceTables` and `ExportWatchTable`. Write side: `CreateWatchTable`, `RenameWatchTable`,
  `DeleteWatchTable`, `CreateWatchTableGroup`, `DeleteWatchTableGroup`, `ImportWatchTable`.
- __External source files__: `GetExternalSources`, `GetExternalSourceInfo`,
  `CreateExternalSourceFromFile`, `DeleteExternalSource`, `CreateExternalSourceGroup`,
  `DeleteExternalSourceGroup` and `GenerateBlocksFromSource`.
- __Cross references__: `GetCrossReferences` for a whole PLC software or for one block, type,
  tag table, tag or block group. Because `Sources -> References -> Locations` nests three deep
  and source children recurse, the tool takes `maxDepth` (default 1, maximum 3) and reports a
  `Truncated` flag with counts instead of returning megabytes.
- __Blocks and types__: `CreateBlockGroup`, `DeleteBlockGroup`, `CreateTypeGroup`,
  `DeleteTypeGroup`, `DeleteBlock`, `RenameBlock`, `DeleteType`, `RenameType`, `CreateFB`,
  `CreateInstanceDB`, plus `CopyBlock`, `MoveBlock`, `CopyType` and `MoveType`.
- `Portal.GetTypePath(PlcType)`, the counterpart to `GetBlockPath(PlcBlock)`.
- `Operation.Run`, the single exception-decoration point that `docs/error-model.md` prescribes.
  It wraps a non-`PortalException` into one, stamps context into `Exception.Data`, logs once
  (nested calls do not re-log) and rethrows. It also serializes all Openness traffic behind a
  `Monitor`; a `SemaphoreSlim` would self-deadlock, because portal methods call one another.
- `PortalErrorCode` gains `ImportFailed`, `CreateFailed`, `DeleteFailed`, `RenameFailed`,
  `NotSupported` and `WriteDisabled`. Existing members keep their order and values.

- __PLC data types as SIMATIC Source Documents__ (TIA Portal V21+): `ExportTypeAsDocuments` and
  `ExportTypesAsDocuments`, plus the write-gated `ImportTypeFromDocuments` and
  `ImportTypesFromDocuments`. Until now only program blocks could be written as documents - the
  readable, git-diffable form where `<Name>.s7dcl` holds the SCL/LAD source text and the
  optional `<Name>.s7res` the comments; every other export produced SimaticML XML. Openness only
  added `PlcType.ExportAsDocuments` and `PlcTypeComposition.ImportFromDocuments` in V21, hence
  the higher version gate than the V20 block tools. Tag tables and watch tables have no document
  API in V21 and remain XML-only.
  File names come from TIA Portal rather than from a hardcoded extension: an export reports the
  files it actually wrote (`DocumentExportResult.ExportedDocuments`, unioned with what is on
  disk) and a batch import discovers a document set by base name across a known extension set.
  Deleting a previous export stays restricted to `.s7dcl`/`.s7res`, so a hand-written `.scl` or
  `.udt` in the same directory is never removed.
  Unlike `ExportBlocksAsDocuments`, which only logs its failures, the bulk type export returns
  its inconsistent and failed types so the response can name them. The two type import tools sit
  in the `--allow-write` surface, where project-mutating tools belong; the older
  `ImportFromDocuments` and `ImportBlocksFromDocuments` remain ungated, which is a known
  inconsistency in those block tools rather than a pattern the new tools follow.

- __Ten comfort tools__ that shorten the path between a question and an answer. All read-only
  except where noted, and none change an existing tool's contract.
  - `GetBlockSource` / `GetTypeSource` return an object's source text inline instead of making
    the caller export a file and open it. Openness has no in-memory block body, so the readers
    export into a temp scratch directory and remove it again. STL and mixed-language blocks
    have no SIMATIC Source Document at all, so those fall back to XML and say so in `Format`.
  - `GetBlockInterface` lists a data block's members from `DataBlock.Interface` without any
    export, and works on inconsistent blocks. Data blocks only - V21 Openness offers no
    interface accessor for FB, FC or OB.
  - `FindInCode` searches the program text with a regular expression. Every other filter in the
    server matches object names only.
  - `CompileSoftware` now returns the whole `CompilerResult.Messages` tree flattened to
    `{path, state, description}` with error and warning counts, instead of one stringified
    sentence. Warnings are a successful compile with detail; only errors fail the call.
  - `GetPlcSummary` replaces six discovery calls: counts per area, a programming-language
    histogram, and the inconsistent and know-how-protected objects.
  - `WhereUsed` answers "what uses this?" from a bare name, flattening the cross-reference tree.
  - `ResolveObjectPath` turns a bare or partial name into the root-relative path the other tools
    need, across all six object areas. The `Path` property is also no longer commented out on
    `ResponseBlockInfo` and `ResponseTypeInfo`, so `GetBlocks` and `GetTypes` finally return
    round-trippable paths - exporting one type is now one call instead of three.
  - `OpenTiaProject` connects, opens and returns the device and PLC software paths in one call.
  - `ExportPlcAsSourceTree` snapshots a whole PLC to a git-ready folder tree in one call.
  - `PreviewImport` reports what an import would create, overwrite or collide with, without
    touching the project - including the PLC-global data type name rule.
- __Atomic, undoable writes.__ Every one of the write tools now runs inside
  `ExclusiveAccess.Transaction`, so a tool call commits as a unit and appears in the TIA Portal
  undo stack as one named entry. A body that throws rolls back instead of leaving the project
  half-edited (verified against a live V21). If TIA Portal refuses exclusive access the write
  still runs unwrapped, so this can never turn a working write into a failure.

### Changed

- `GetSoftwareTree` renders three further sections - PLC tags, watch and force tables, and
  external source files - and takes a `sections` argument accepting any comma separated subset
  of `blocks,types,tags,watch,sources` (default `all`) so the output stays manageable on a large
  PLC. Existing single-argument callers are unaffected.
- `Portal` and `McpServer` are now `partial` and split by area (`Portal.Tags.cs`,
  `Portal.WatchTables.cs`, `Portal.MoveCopy.cs`, `McpServer.Tags.cs`, ...). The generic path
  helpers in `Portal.Resolve.cs` (`WalkGroups`, `BuildGroupPath`, `WalkRecursive`) now back the
  existing block and type resolvers as well, so all five group hierarchies share one traversal.
- `Diagnostics.Run` takes an optional `bool allowWrite`. The flag is passed in rather than read
  from `WritePolicy`, so the Siemens layer keeps no dependency on the MCP layer.
- 27 read tools and all 37 write tools publish an `outputSchema` and return `structuredContent`
  (previously 13).

### Fixed

- The software tree omitted external source files even though the `GetSoftwareTree` description
  had always promised them.
- `GetBlockPath` returned paths prefixed with the `Program blocks` system group, which
  `GetBlock` then rejected - so the "Did you mean ...?" suggestions on a failed `ExportBlock`
  named paths that could not be used. Path building now takes an `includeSystemRoot` flag:
  suggestions are root-relative and round-trip, while `preservePath` exports keep the existing
  on-disk layout unchanged.
- `ExportTagTable` with `preservePath` wrote the group structure directly below `exportPath`,
  while block and type exports place theirs below the system folder (`Program blocks`,
  `PLC data types`). Tag tables now land in `<exportPath>/PLC tags/...`, using the system group
  name as TIA Portal reports it in the current interface language. `ImportTagTable` accepts a
  leading `PLC tags` segment in `groupPath` so the exported layout can be fed straight back.
- `--doctor --allow-write` reported write mode as disabled. `WritePolicy.AllowWrite` was only
  assigned inside `RunStdioHost`, which `--doctor` returns before reaching; it is now set in
  `Main`.

### Known gaps

- `CreateWatchTableEntry` and `DeleteWatchTableEntry` are not implemented. `PlcWatchTable.Entries`
  is a `PlcTableCommentEntryComposition` whose only typed creator produces a comment row; a real
  entry requires the untyped `IEngineeringComposition.Create(typeof(PlcWatchTableEntry), ...)`
  path, whose required attribute names must first be read from `GetCreationInfos()` against a
  live project rather than guessed.
- Openness offers no move or copy operation for blocks and types, so `CopyBlock`, `MoveBlock`,
  `CopyType` and `MoveType` are composed from export, import and - for a move - deleting the
  source after the import succeeds. Two consequences are visible to callers: the object must be
  consistent, and its block number travels with it, so importing into the same PLC can collide.

## [0.1.0] - 2026-09-07

Upgrade to the current MCP .NET SDK and adopt the newer protocol surface.

### Breaking

- Tool failures are no longer JSON-RPC errors. `ModelContextProtocol` 2.x turns an
  `McpException` thrown from a tool into a `CallToolResult` with `isError: true`, carrying
  the message as text content. Clients that inspected JSON-RPC `error.code` (`InvalidParams`,
  `InternalError`, ...) must read the tool result's `isError` flag and message instead.
  `McpErrorCode` was removed from all 75 throw sites; error codes now live only on the
  derived `McpProtocolException`, which is reserved for protocol-level faults.

### Added

- Environment diagnostics ('doctor'), available two ways: the `--doctor` command line argument
  prints a report and exits without starting the MCP server, and the new `Doctor` tool returns the
  same report plus structured content to MCP clients. Both report the connection state, the open
  project, the active TIA major version, every installed TIA Portal version >= V21 (with a check
  that its Openness assemblies and the Portal executable are present), and membership in the
  `Siemens TIA Openness` user group. Read-only throughout: unlike `Openness.IsUserInGroup`, the
  new `Openness.CheckUserInGroup` never adds the user to the group.
- `Engineering.GetTiaPortalInstallPath(int)` resolves the install path of any TIA major version and
  no longer depends on the `TIAP{version}\TIA_Opns` registry sub key alone - installations that do
  not write that key are now found via their other product sub keys, which carry the same path.

### Changed

- Siemens TIA Portal Openness updated to V21. `Siemens.Collaboration.Net.TiaPortal.Packages.Openness` 20.0.1744190253 -> 21.0.1765349347 and
  `Siemens.Collaboration.Net.TiaPortal.Openness.Resolver` 1.1.1725480302 -> 2.0.1765367256. The default
  TIA major version is now 21 (`Openness.Initialize`, `Program.Main`); older versions remain reachable via
  `--tia-major-version`. `Engineering.Resolver` now also excludes `V21` directories when targeting another
  version, and the test `App.config` probing path points at `Portal V21`. A machine with TIA Portal V21
  Openness installed is now required to build.
- `ModelContextProtocol` 0.3.0-preview.4 -> 2.2.0; `Microsoft.Extensions.Hosting`
  10.0.0-preview.4 -> 10.0.10. Negotiated protocol revisions are now `2024-11-05`,
  `2025-03-26`, `2025-06-18` and `2025-11-25`.
- `initialize` now reports `serverInfo` (name, title, version) and `instructions` telling the
  client to call `Connect` and `OpenProject` first and how to discover path arguments.
- Progress reporting for `ExportBlocks`, `ExportTypes`, `ExportBlocksAsDocuments` and
  `ImportBlocksFromDocuments` moved from hand-rolled `notifications/progress` calls to the
  SDK-injected `IProgress<ProgressNotificationValue>`. The removed `IMcpServer` and
  `RequestContext<CallToolRequestParams>` parameters were SDK-injected and never part of the
  tool input schemas, so the wire-visible schemas are unchanged. Progress notifications are
  emitted only when the client supplies a `progressToken`, as before; the non-standard
  `Error` field previously sent on failure notifications is gone.
- Tools and prompts are registered explicitly (`WithTools`/`WithPrompts`) instead of by
  assembly scanning, giving a stable `tools/list` order.

### Added

- All 30 tools carry a `title` and behaviour annotations: 13 read-only `Get*` tools are
  `readOnlyHint: true`; project mutations (`SaveProject`, `SaveAsProject`, `CloseProject`),
  all export tools (they overwrite files already present at the target path) and all import tools
  are `destructiveHint: true`. Everything is `openWorldHint: false`.
- The 13 read-only tools publish an `outputSchema` and return `structuredContent`.

### Removed

- `src/TiaMcpServer/packages.config` — a stale packages.config-era leftover pinning
  `ModelContextProtocol` 0.2.0-preview.1. The project has used SDK-style `PackageReference`
  for some time and the build ignored this file.

## [0.0.16] - 2025-09-02

- New: ImportFromDocuments and ImportBlocksFromDocuments (V20+)
- Guard: Version checks for export/import as documents (V20+)
- UX: Pre-check .s7res for missing en-US tags; warnings surfaced in responses
- Docs: README updates, prompts note V20+ and known LAD en-US limitation
- Refactor: Updated all McpException throws to SDK signature with McpErrorCode
- Chore: Added TODOs for tests/docs

## [0.0.15] - 2025-08-30

- prompts improved
- long running tasks as async tasks

## [0.0.14] - 2025-08-18

- better structure/tree format
- new GetSoftwareTree()
- bugfixes

## [0.0.13] - 2025-08-14

- logging integrated
- prompts added

## [0.0.12] - 2025-08-07

- export path fixed

## [0.0.11] - 2025-08-07

- project structure formatted as markdown code

## [0.0.10] - 2025-08-07

- tool responses improved

## [0.0.9] - 2025-08-04

- export of blocks and types with 'preservePath' option
- new tools
- some infos with attributes

## [0.0.8] - 2025-08-01

- improved jsonrpc responses
- updated dependencies

## [0.0.7] - 2025-07-18

- new GetState()
- return values fixed

## [0.0.6] - 2025-07-16

- refactored code to use new TIA Portal API
- only blocks (OB/FB/FC/DB) and types (UDT) are now retrieved from the PLC software
- use regex to filter blocks and types
- import of blocks and types to PLC software

## [0.0.5] - 2025-07-11

- locating of plc software by softwarePath. This makes it possible to access plc software in groups/subgroups
- new tool: retrieving of project structure as text
- new tool: compile plc software

## [0.0.4] - 2025-06-30

- opens local session or projects, depending on project file extension

## [0.0.3] - 2025-06-23

- Release on Visual Studio Code Narketplace

