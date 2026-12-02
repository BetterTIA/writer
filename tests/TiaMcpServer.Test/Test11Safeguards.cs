using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using TiaMcpServer.ModelContextProtocol;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.Test
{
    /// <summary>
    /// Tests for the write safeguards of the ANet fork that need no project: the content hash
    /// an import compares before writing, and the audit record. These tests do not connect to
    /// TIA Portal.
    /// </summary>
    [TestClass]
    public class Test11Safeguards
    {
        #region content hash

        [TestMethod]
        public void Test_1100_ContentHash_HasTheDocumentedShape()
        {
            var hash = ContentHash.OfBytes(ContentHash.Xml, Encoding.UTF8.GetBytes("<Document />"));

            StringAssert.StartsWith(hash, "xml:sha256:");
            Assert.AreEqual("xml:sha256:".Length + 64, hash.Length);
            Assert.AreEqual(ContentHash.Xml, ContentHash.FormatOf(hash));
        }

        [TestMethod]
        public void Test_1101_ContentHash_IsStableAndSensitive()
        {
            var a = ContentHash.OfBytes(ContentHash.Xml, Encoding.UTF8.GetBytes("abc"));
            var b = ContentHash.OfBytes(ContentHash.Xml, Encoding.UTF8.GetBytes("abc"));
            var c = ContentHash.OfBytes(ContentHash.Xml, Encoding.UTF8.GetBytes("abd"));

            Assert.AreEqual(a, b);
            Assert.AreNotEqual(a, c);
        }

        [TestMethod]
        public void Test_1102_ContentHash_PartsCannotShiftIntoEachOther()
        {
            var ab = ContentHash.OfBytes(ContentHash.Documents, Encoding.UTF8.GetBytes("ab"), Encoding.UTF8.GetBytes("c"));
            var a_bc = ContentHash.OfBytes(ContentHash.Documents, Encoding.UTF8.GetBytes("a"), Encoding.UTF8.GetBytes("bc"));

            Assert.AreNotEqual(ab, a_bc);
        }

        [TestMethod]
        public void Test_1103_ContentHash_OfFiles_TreatsAMissingFileAsEmpty()
        {
            var directory = Path.Combine(Path.GetTempPath(), "tiamcp-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try
            {
                var dcl = Path.Combine(directory, "FB_1.s7dcl");
                File.WriteAllText(dcl, "FUNCTION_BLOCK FB_1");

                var withMissingRes = ContentHash.OfFiles(ContentHash.Documents, dcl, Path.Combine(directory, "FB_1.s7res"));
                var expected = ContentHash.OfBytes(ContentHash.Documents, File.ReadAllBytes(dcl), Array.Empty<byte>());

                Assert.AreEqual(expected, withMissingRes);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void Test_1103b_ContentHash_OfFiles_NoFilesNoHash_AndContentDecides()
        {
            var directory = Path.Combine(Path.GetTempPath(), "tiamcp-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try
            {
                var dcl = Path.Combine(directory, "FB_1.s7dcl");
                var res = Path.Combine(directory, "FB_1.s7res");

                Assert.IsNull(ContentHash.OfFiles(ContentHash.Documents, dcl, res));
                Assert.ThrowsException<PortalException>(() => ContentHash.Verify(ContentHash.OfBytes(ContentHash.Documents, new byte[1]), null, "FB_1"));

                File.WriteAllText(dcl, "v1");
                var h1 = ContentHash.OfFiles(ContentHash.Documents, dcl, res);
                File.WriteAllText(dcl, "v2");

                Assert.IsNotNull(h1);
                Assert.AreNotEqual(h1, ContentHash.OfFiles(ContentHash.Documents, dcl, res));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [TestMethod]
        public void Test_1103c_DocumentsDirectory_FollowsPreservePathAndSystemRoot()
        {
            Assert.AreEqual(@"C:\out", Portal.DocumentsDirectory(@"C:\out", null));
            Assert.AreEqual(@"C:\out", Portal.DocumentsDirectory(@"C:\out", ""));
            Assert.AreEqual(@"C:\out\Program blocks\1_Tests", Portal.DocumentsDirectory(@"C:\out", "Program blocks/1_Tests"));
        }

        [TestMethod]
        public void Test_1104_ContentHash_FormatOf_RejectsMalformedHashes()
        {
            foreach (var bad in new[] { "", "sha256:abc", "xml:md5:" + new string('0', 32), "xml:sha256:" + new string('0', 63), "xml:sha256:" + new string('g', 64) })
            {
                var ex = Assert.ThrowsException<PortalException>(() => ContentHash.FormatOf(bad), bad);
                Assert.AreEqual(PortalErrorCode.InvalidParams, ex.Code);
            }
        }

        [TestMethod]
        public void Test_1105_ContentHash_Verify_NamesTheChangedObject()
        {
            var old = ContentHash.OfBytes(ContentHash.Xml, Encoding.UTF8.GetBytes("v1"));
            var now = ContentHash.OfBytes(ContentHash.Xml, Encoding.UTF8.GetBytes("v2"));

            ContentHash.Verify(old, old, "Station1/FB_Conveyor");
            ContentHash.Verify(" " + old.ToUpperInvariant() + " ", old, "Station1/FB_Conveyor");

            var ex = Assert.ThrowsException<PortalException>(() => ContentHash.Verify(old, now, "Station1/FB_Conveyor"));

            Assert.AreEqual(PortalErrorCode.InvalidState, ex.Code);
            StringAssert.StartsWith(ex.Message, "state_changed:");
            StringAssert.Contains(ex.Message, "Station1/FB_Conveyor");
            StringAssert.Contains(ex.Message, "Nothing was written");
        }

        #endregion

        #region audit

        private static IDictionary<string, JsonElement> Arguments(string json) =>
            JsonDocument.Parse(json).RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());

        [TestMethod]
        public void Test_1110_AuditRecord_IsOneJsonLineWithTheCallAndItsOutcome()
        {
            var started = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Local);

            var line = WriteAudit.Record("RenameTags", Arguments("{\"softwarePath\":\"PLC_1\",\"renames\":\"A=B\",\"dryRun\":true,\"portalId\":1234}"), started, 42, true, "Dry run: 1 tag(s) would be renamed.");

            Assert.IsFalse(line.Contains("\n"), "one line per call");

            var record = JsonDocument.Parse(line).RootElement;

            Assert.AreEqual("RenameTags", record.GetProperty("tool").GetString());
            Assert.AreEqual(started.ToString("o"), record.GetProperty("time").GetString());
            Assert.IsTrue(record.GetProperty("dryRun").GetBoolean());
            Assert.IsTrue(record.GetProperty("ok").GetBoolean());
            Assert.AreEqual(42, record.GetProperty("durationMs").GetInt64());
            Assert.AreEqual("A=B", record.GetProperty("args").GetProperty("renames").GetString());
            Assert.AreEqual(1234, record.GetProperty("args").GetProperty("portalId").GetInt64());
            Assert.AreEqual("Dry run: 1 tag(s) would be renamed.", record.GetProperty("message").GetString());
        }

        [TestMethod]
        public void Test_1111_AuditRecord_CutsLongArgumentsAndKeepsNoBlockContent()
        {
            var content = new string('x', 5000);

            var line = WriteAudit.Record("ImportXmlBlock", Arguments("{\"xml\":\"" + content + "\",\"dryRun\":\"false\"}"), DateTime.Now, 1, false, new string('m', 1000));
            var record = JsonDocument.Parse(line).RootElement;
            var xml = record.GetProperty("args").GetProperty("xml").GetString()!;

            Assert.IsTrue(xml.Length < 250, "a long argument is cut");
            StringAssert.EndsWith(xml, "...(+4800 chars)");
            Assert.IsFalse(record.GetProperty("dryRun").GetBoolean(), "a string 'false' counts as a real run");
            Assert.IsFalse(record.GetProperty("ok").GetBoolean());
            Assert.IsTrue(record.GetProperty("message").GetString()!.Length < 600, "the message is cut as well");
        }

        [TestMethod]
        public void Test_1112_AuditRecord_WithoutArguments_StillRecordsTheCall()
        {
            var record = JsonDocument.Parse(WriteAudit.Record("SaveProject", null, DateTime.Now, 7, true, null)).RootElement;

            Assert.AreEqual("SaveProject", record.GetProperty("tool").GetString());
            Assert.AreEqual(JsonValueKind.Null, record.GetProperty("dryRun").ValueKind);
            Assert.AreEqual(JsonValueKind.Null, record.GetProperty("message").ValueKind);
            Assert.AreEqual(0, record.GetProperty("args").EnumerateObject().Count());
        }

        [TestMethod]
        public void Test_1113_Audit_TracksEveryWriteToolAndNoReadTool()
        {
            Engineering.TiaMajorVersion = Settings.TiaMajorVersion;
            Openness.Initialize(Engineering.TiaMajorVersion);
            AppDomain.CurrentDomain.AssemblyResolve -= Engineering.Resolver;
            AppDomain.CurrentDomain.AssemblyResolve += Engineering.Resolver;

            Program.BuildTools(allowWrite: true);

            Assert.IsTrue(WriteAudit.IsTracked("RenameTags"));
            Assert.IsTrue(WriteAudit.IsTracked("ConfigureNode"));
            Assert.IsFalse(WriteAudit.IsTracked("GetTags"));
            Assert.IsFalse(WriteAudit.IsTracked(null));
        }

        [TestMethod]
        public void Test_1114_Audit_FileIsMonthlyAndOutsideTheRepository()
        {
            var path = WriteAudit.FilePath(new DateTime(2026, 3, 15));

            StringAssert.EndsWith(path, "writer-audit-2026-03.jsonl");
            Assert.IsFalse(path.StartsWith(Directory.GetCurrentDirectory(), StringComparison.OrdinalIgnoreCase));
        }

        #endregion

        #region silent outcomes (compile, document export)

        [TestMethod]
        public void Test_1150_CompileNotes_ReportSafetyAndWhatNeedsARebuild()
        {
            var none = new List<string>();
            var fBlocks = new List<string> { "Safety/F_Main", "Safety/F_Valve" };
            var still = new List<string> { "Line/FB_Station (fail-safe)" };

            Assert.AreEqual(string.Empty, McpServer.CompileNotes(false, false, none, none, false), "no safety program, nothing left: no note");
            StringAssert.Contains(McpServer.CompileNotes(true, true, none, none, false), "no fail-safe block was inconsistent");

            var safety = McpServer.CompileNotes(true, false, fBlocks, none, false);
            StringAssert.Contains(safety, "SAFETY: 2 fail-safe block(s)");
            StringAssert.Contains(safety, "Safety/F_Main, Safety/F_Valve");
            StringAssert.Contains(safety, "changes its signature");
            StringAssert.Contains(safety, "safety password");
            Assert.IsFalse(McpServer.CompileNotes(true, true, fBlocks, none, false).Contains("safety password"), "logged on: no password hint");

            var rebuild = McpServer.CompileNotes(false, false, none, still, false);
            StringAssert.Contains(rebuild, "still inconsistent after the compile (1): Line/FB_Station (fail-safe)");
            StringAssert.Contains(rebuild, "rebuild all");

            StringAssert.Contains(McpServer.CompileNotes(true, false, none, none, true), "pass 'password'");
            Assert.IsFalse(McpServer.CompileNotes(true, true, none, none, true).Contains("pass 'password'"));
        }

        [TestMethod]
        public void Test_1152_CompileSafetyRefusal_WithoutAllowFailsafeNothingIsCompiled()
        {
            // ANet never compiles the F-program on its own: only after the operator named the blocks (allowFailsafe=true).
            var affected = new List<string> { "Safety/F_Main", "Data/DB_Safe (used by fail-safe F_Main)" };
            var refusal = McpServer.CompileSafetyRefusal("PLC_1", affected, false);

            StringAssert.Contains(refusal, "would compile the safety program (2 block(s): Safety/F_Main, Data/DB_Safe (used by fail-safe F_Main))");
            StringAssert.Contains(refusal, "nothing was compiled");
            StringAssert.Contains(refusal, "confirm these blocks by name");
            StringAssert.Contains(refusal, "allowFailsafe=true");
            StringAssert.Contains(refusal, "compile in TIA Portal themselves");
            Assert.IsNull(McpServer.CompileSafetyRefusal("PLC_1", affected, true), "confirmed: compile");
            Assert.IsNull(McpServer.CompileSafetyRefusal("PLC_1", new List<string>(), false), "safety program untouched: compile");
        }

        [TestMethod]
        public void Test_1153_CompileErrorSummary_KeepsTheNetworkBelowAGenericBlockError()
        {
            // P5: TIA Portal hangs the network and the cause below "Block could not be compiled."; only the parent came through.
            var messages = new List<CompileMessage>
            {
                new CompileMessage { Path = "PLC_1", State = "Error", Description = "1 error", Depth = 0 },
                new CompileMessage { Path = "FB_Station", State = "Error", Description = "Block could not be compiled.", Depth = 1 },
                new CompileMessage { Path = "Network 5", State = "Error", Description = "Invalid operand", Depth = 2 },
                new CompileMessage { Path = "Network 6", State = "Warning", Description = "Unused output", Depth = 2 },
                new CompileMessage { Path = "FC_Other", State = "Error", Description = "Block could not be compiled.", Depth = 1 }
            };

            var summary = McpServer.CompileErrorSummary(messages);

            Assert.AreEqual("PLC_1 > FB_Station > Network 5: Invalid operand | PLC_1 > FC_Other: Block could not be compiled.", summary);

            // No message marked Error: every text, never an empty reason.
            var unmarked = new List<CompileMessage> { new CompileMessage { Path = "FB_Station", State = "Information", Description = "permission to modify the safety program is missing", Depth = 0 } };
            Assert.AreEqual("FB_Station: permission to modify the safety program is missing", McpServer.CompileErrorSummary(unmarked));
            Assert.AreEqual("TIA Portal returned no message text", McpServer.CompileErrorSummary(new List<CompileMessage>()));

            // An error below without text gets no line, so its parent keeps one.
            var blank = new List<CompileMessage>
            {
                new CompileMessage { Path = "FB_Station", State = "Error", Description = "Block could not be compiled.", Depth = 0 },
                new CompileMessage { Path = "Network 5", State = "Error", Description = "", Depth = 1 },
                new CompileMessage { Path = "FC_Other", State = "Error", Description = "Invalid operand", Depth = 0 }
            };
            Assert.AreEqual("FB_Station: Block could not be compiled. | FC_Other: Invalid operand", McpServer.CompileErrorSummary(blank));

            var many = Enumerable.Range(1, 7).Select(i => new CompileMessage { Path = "N" + i, State = "Error", Description = "e", Depth = 0 }).ToList();
            StringAssert.EndsWith(McpServer.CompileErrorSummary(many), "N5: e | ... (2 more)");
        }

        [TestMethod]
        public void Test_1154_FailsafeCompileNote_NamesTheFailsafeBlocks()
        {
            Assert.AreEqual(string.Empty, McpServer.FailsafeCompileNote(new List<string>()));

            var note = McpServer.FailsafeCompileNote(new List<string> { "Line/DB_Station (used by fail-safe F_Main)" });

            StringAssert.Contains(note, "SAFETY: the safety program uses Line/DB_Station (used by fail-safe F_Main)");
            StringAssert.Contains(note, "allowFailsafe=true");
            StringAssert.Contains(note, "confirmed these blocks by name");
        }

        [TestMethod]
        public void Test_1155_FailsafeCompileNotice_ReportsTheFSignatureLoudly()
        {
            // Honza 2. 12.: a compile may change the F-signature, but never silently.
            Assert.IsNull(FailsafeCompileNotice.From(false, null, null, false, null), "no safety program: no notice");

            var changed = FailsafeCompileNotice.From(true, 0x1A2B3C4D, 0xCAFE0001, true, null)!;
            Assert.AreEqual(true, changed.Compiled);
            Assert.AreEqual("F-PROGRAM COMPILED - F-signature changed: 0x1A2B3C4D -> 0xCAFE0001.", changed.Message);
            Assert.AreEqual("0x1A2B3C4D", changed.SignatureBefore);
            StringAssert.StartsWith(McpServer.FailsafePrefix(changed), "F-PROGRAM COMPILED");
            // The contract the Editor reads: compiled is a JSON true/false or the string "maybe".
            var json = JsonSerializer.Serialize(new ResponseCompileSoftware { Failsafe = changed }, global::ModelContextProtocol.McpJsonUtilities.DefaultOptions);
            StringAssert.Contains(json, "\"failsafe\":{\"compiled\":true,\"signatureBefore\":\"0x1A2B3C4D\",\"signatureAfter\":\"0xCAFE0001\",\"usedBy\":[]");

            var same = FailsafeCompileNotice.From(true, 0xAB, 0xAB, true, null)!;
            Assert.AreEqual(false, same.Compiled);
            Assert.AreEqual("F-signature unchanged (0x000000AB).", same.Message);

            // Signature not readable: cautious, never silent.
            var maybe = FailsafeCompileNotice.From(true, 0xAB, null, true, new List<string> { "Line/DB_Station (used by fail-safe F_Main)" })!;
            Assert.AreEqual("maybe", maybe.Compiled);
            StringAssert.StartsWith(maybe.Message, "F-PROGRAM MAY HAVE BEEN COMPILED");
            StringAssert.Contains(maybe.Message, "(after the compile)");
            StringAssert.Contains(maybe.Message, "Line/DB_Station (used by fail-safe F_Main)");
            Assert.AreEqual(1, maybe.UsedBy.Count);

            Assert.AreEqual("maybe", FailsafeCompileNotice.From(true, null, null, true, null)!.Compiled, "fail-safe users unreadable");
            Assert.AreEqual("maybe", FailsafeCompileNotice.From(true, null, null, null, new List<string>())!.Compiled, "login state unreadable");
            // No fail-safe user found is no proof (cross references, a whole-software compile).
            var noUser = FailsafeCompileNotice.From(true, null, null, true, new List<string>())!;
            Assert.AreEqual("maybe", noUser.Compiled, "logged on (or no password), no fail-safe user found");
            var noUserJson = JsonSerializer.Serialize(new ResponseCompileSoftware { Failsafe = noUser }, global::ModelContextProtocol.McpJsonUtilities.DefaultOptions);
            StringAssert.Contains(noUserJson, "\"compiled\":\"maybe\"");
            Assert.IsFalse(noUserJson.Contains("signatureBefore"), "an unread signature is left out of the JSON, not null");

            // Only the password gate allows "not compiled", and the wording stays hedged.
            var notLoggedOn = FailsafeCompileNotice.From(true, null, null, false, null)!;
            Assert.AreEqual(false, notLoggedOn.Compiled);
            StringAssert.StartsWith(notLoggedOn.Message, "F-program presumably not compiled");
            StringAssert.Contains(notLoggedOn.Message, "password-protected");
        }

        [TestMethod]
        public void Test_1151_BlockExportOutcome_NothingExportedIsAnError()
        {
            // R1: in online mode every block failed and the tool reported success with 0 blocks.
            var online = new List<string> { "FB1: not supported (The operation is not supported in online mode)", "FB2: not supported (... online mode)" };
            var (error, warning) = McpServer.BlockExportOutcome(2, 0, online);

            Assert.IsNull(warning);
            StringAssert.Contains(error, "None of the 2 matching block(s) was exported");
            StringAssert.Contains(error, "FB1: not supported");
            StringAssert.Contains(error, "go offline");

            (error, warning) = McpServer.BlockExportOutcome(3, 2, new List<string> { "FB3: inconsistent, not exported (compile it first)" });
            Assert.IsNull(error);
            StringAssert.Contains(warning, "WARNING: 1 block(s) not exported: FB3: inconsistent");
            Assert.IsFalse(warning!.Contains("offline"));

            Assert.AreEqual((null, null), McpServer.BlockExportOutcome(2, 2, new List<string>()));
            Assert.AreEqual((null, null), McpServer.BlockExportOutcome(1, 0, new List<string>()));

            // An inconsistent block alone is no error: the Editor compiles it and exports again.
            (error, warning) = McpServer.BlockExportOutcome(1, 0, new List<string> { $"FB4: {Portal.InconsistentNotExported}" });
            Assert.IsNull(error);
            StringAssert.Contains(warning, "FB4: inconsistent");
            StringAssert.Contains(McpServer.BlockExportOutcome(9, 0, Enumerable.Range(1, 9).Select(i => $"B{i}: x").ToList()).Error, "(4 more)");
        }

        #endregion
    }
}
