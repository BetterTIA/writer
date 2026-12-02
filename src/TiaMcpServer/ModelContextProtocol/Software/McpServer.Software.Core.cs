using ModelContextProtocol;
using ModelContextProtocol.Server;
using Siemens.Engineering.Compiler;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using TiaMcpServer.Siemens;

namespace TiaMcpServer.ModelContextProtocol
{
    public static partial class McpServer
    {
        #region plc software

        [McpServerTool(Name = "GetSoftwareInfo", Title = "Get software info", ReadOnly = true, OpenWorld = false, UseStructuredContent = true), Description("Show name, description and attributes of one PLC software")]
        public static ResponseSoftwareInfo GetSoftwareInfo(
            [Description("softwarePath: defines the path in the project structure to the PLC software")] string softwarePath)
        {
            try
            {
                var software = Portal.GetPlcSoftware(softwarePath);
                if (software is not null)
                {

                    var attributes = Helper.GetAttributeList(software);

                    return new ResponseSoftwareInfo
                    {
                        Message = $"Software info retrieved from '{softwarePath}'",
                        Name = software.Name,
                        Attributes = attributes,
                        Description = software.ToString(),
                        Meta = new JsonObject
                        {
                            ["timestamp"] = DateTime.Now,
                            ["success"] = true
                        }
                    };
                }
                else
                {
                    throw new McpException($"Software not found at '{softwarePath}'");
                }
            }
            catch (Exception ex) when (ex is not McpException)
            {
                throw new McpException($"Unexpected error retrieving software info from '{softwarePath}': {ex.Message}", ex);
            }
        }

        [McpServerTool(Name = "CompileSoftware", Title = "Compile software", Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true),
         Description("Compile the PLC software and report every compiler message with the object it belongs to, so errors can be fixed without re-reading the whole PLC. Warnings are reported as a successful compile with detail; only errors fail the call. " +
                     "This is the recovery when CompileBlock leaves blocks inconsistent. Openness offers no 'rebuild all': blocks still inconsistent afterwards are listed (StillInconsistent) and then need Compile > Software (rebuild all) in TIA Portal by hand. " +
                     "When the compile would cover the safety program (fail-safe blocks inconsistent, or inconsistent blocks that fail-safe blocks use) it is refused and nothing is compiled, unless allowFailsafe=true; those blocks are listed (FailsafeInconsistent). " +
                     FailsafeNoticeDescription)]
        public static ResponseCompileSoftware CompileSoftware(
            [Description("softwarePath: defines the path in the project structure to the PLC software")] string softwarePath,
            [Description("password: the password of the safety program, needed only when the compile covers it; default: no password")] string password = "",
            [Description("allowFailsafe: true allows a compile that covers the safety program, which changes its F-signature - only after the operator confirmed the listed blocks by name")] bool allowFailsafe = false)
        {
            TiaMcpServer.Siemens.FailsafeCompileNotice? failsafe = null;

            try
            {
                var (safetyProgram, loggedOn, failsafeInconsistent) = Portal.SafetyBeforeCompile(softwarePath);

                if (CompileSafetyRefusal(softwarePath, failsafeInconsistent, allowFailsafe) is string refusal)
                {
                    throw new McpException(refusal);
                }

                var safetyBefore = Portal.ReadFailsafeSignature(softwarePath);
                CompilerResult? compiled;

                try
                {
                    compiled = Portal.CompileSoftware(softwarePath, password);
                }
                catch (PortalException pex)
                {
                    throw new McpException(FailsafePrefix(Portal.FailsafeAfterCompile(softwarePath, safetyBefore, () => failsafeInconsistent)) +
                                           TiaMcpServer.Siemens.ErrorDetail.Append(pex.Message, pex), pex);
                }

                var result = compiled ?? throw new McpException($"Failed compiling software '{softwarePath}': no project is open.");
                failsafe = Portal.FailsafeAfterCompile(softwarePath, safetyBefore, () => failsafeInconsistent);
                var stillInconsistent = Portal.InconsistentBlocks(softwarePath);

                var messages = FlattenCompilerMessages(result.Messages, 0).ToList();
                var state = result.State.ToString();
                var failed = result.State == CompilerResultState.Error;
                var notes = CompileNotes(safetyProgram, loggedOn || !string.IsNullOrEmpty(password), failsafeInconsistent, stillInconsistent, failed);

                var response = new ResponseCompileSoftware
                {
                    Message = FailsafePrefix(failsafe) + $"Compiling '{softwarePath}' finished with state '{state}': " +
                              $"{result.ErrorCount} error(s), {result.WarningCount} warning(s)" + notes,
                    State = state,
                    ErrorCount = result.ErrorCount,
                    WarningCount = result.WarningCount,
                    Messages = messages,
                    SafetyProgram = safetyProgram,
                    FailsafeInconsistent = failsafeInconsistent,
                    StillInconsistent = stillInconsistent,
                    Failsafe = failsafe,
                    Meta = new JsonObject
                    {
                        ["timestamp"] = DateTime.Now,
                        ["success"] = !failed,
                        ["state"] = state,
                        ["errorCount"] = result.ErrorCount,
                        ["warningCount"] = result.WarningCount,
                        ["messageCount"] = messages.Count,
                        ["safetyProgram"] = safetyProgram,
                        ["failsafeInconsistent"] = failsafeInconsistent.Count,
                        ["stillInconsistent"] = stillInconsistent.Count
                    }
                };

                if (failed)
                {
                    // The message text is what a client surfaces, so name the first few offenders
                    // rather than making the caller re-query to find out what broke.
                    throw new McpException(FailsafePrefix(failsafe) +
                        $"Compiling '{softwarePath}' failed with {result.ErrorCount} error(s), {result.WarningCount} warning(s): " +
                        CompileErrorSummary(messages) + notes);
                }

                return response;
            }
            catch (PortalException pex)
            {
                // failsafe is set right after the compile: a later failing read keeps the notice.
                throw new McpException(FailsafePrefix(failsafe) + TiaMcpServer.Siemens.ErrorDetail.Append(pex.Message, pex), pex);
            }
            catch (Exception ex) when (ex is not McpException)
            {
                throw new McpException(FailsafePrefix(failsafe) + $"Unexpected error compiling software '{softwarePath}': {ex.Message}", ex);
            }
        }

        private const string FailsafeNoticeDescription =
            "On a PLC with a safety program the message starts with what the compile did to it, from the collective F-signature read before and after: " +
            "'F-PROGRAM COMPILED - F-signature changed: old -> new', 'F-signature unchanged', or 'F-PROGRAM MAY HAVE BEEN COMPILED' when the signature could not be read " +
            "(field Failsafe: compiled true/false/\"maybe\", signatureBefore, signatureAfter, usedBy)";

        /// <summary>The F-notice the compile message starts with, so a cut message keeps it.</summary>
        public static string FailsafePrefix(TiaMcpServer.Siemens.FailsafeCompileNotice? notice) =>
            notice == null ? string.Empty : notice.Message + " ";

        /// <summary>
        /// Why CompileSoftware must not run, or null: it would compile the safety program and
        /// allowFailsafe was not given. Like CompileBlock, the Writer never compiles the
        /// safety program on its own - the operator confirms the blocks by name or compiles in TIA Portal.
        /// </summary>
        public static string? CompileSafetyRefusal(string softwarePath, IList<string> failsafeAffected, bool allowFailsafe)
        {
            if (allowFailsafe || failsafeAffected.Count == 0)
            {
                return null;
            }

            return $"Compiling '{softwarePath}' would compile the safety program ({failsafeAffected.Count} block(s): {string.Join(", ", failsafeAffected)}), " +
                   "which changes its F-signature; nothing was compiled. The operator must confirm these blocks by name before a repeat " +
                   "with allowFailsafe=true, or compile in TIA Portal themselves.";
        }

        /// <summary>
        /// The safety and rebuild part of the CompileSoftware message: what the compile covered of
        /// the safety program, and what stays inconsistent - which only a manual
        /// 'Software (rebuild all)' in TIA Portal can still fix, since Openness has none.
        /// </summary>
        /// <param name="canCompileSafety">Logged on to the safety program before, or a password was given.</param>
        public static string CompileNotes(bool safetyProgram, bool canCompileSafety, IList<string> failsafeInconsistent, IList<string> stillInconsistent, bool failed)
        {
            var notes = string.Empty;

            if (failsafeInconsistent.Count > 0)
            {
                notes += $". SAFETY: {failsafeInconsistent.Count} fail-safe block(s) were inconsistent before the compile " +
                         $"({List(failsafeInconsistent)}): the compile covers the safety program and changes its signature" +
                         (canCompileSafety ? string.Empty : "; TIA Portal compiles it only with the safety password ('password') or after a login in TIA Portal");
            }
            else if (safetyProgram)
            {
                notes += ". The PLC has a safety program; no fail-safe block was inconsistent before the compile";
            }

            if (stillInconsistent.Count > 0)
            {
                notes += $". WARNING: still inconsistent after the compile ({stillInconsistent.Count}): {List(stillInconsistent)} - " +
                         "Openness offers no 'rebuild all'; run Compile > Software (rebuild all) in TIA Portal";
            }

            if (failed && safetyProgram && !canCompileSafety)
            {
                notes += ". If the errors concern the safety program, pass 'password' or log on in TIA Portal";
            }

            return notes.Length == 0 ? notes : notes + ".";

            static string List(IList<string> paths) => string.Join(", ", paths.Take(15)) + (paths.Count > 15 ? ", ..." : string.Empty);
        }

        /// <summary>
        /// The text of a failed compile, 'parent > child: description' per line: the deepest
        /// error of each branch, so the network and the cause TIA Portal hangs below a generic
        /// "Block could not be compiled." are not lost behind it. When no message is marked
        /// Error, every message with a description - a failed compile never comes back without text.
        /// </summary>
        /// <param name="messages">The flattened tree from FlattenCompilerMessages, in its order.</param>
        public static string CompileErrorSummary(IList<CompileMessage> messages, int max = 5)
        {
            static bool IsError(CompileMessage m) => string.Equals(m.State, nameof(CompilerResultState.Error), StringComparison.OrdinalIgnoreCase);

            var trail = new List<string>();
            var errors = new List<string>();
            var all = new List<string>();

            for (var i = 0; i < messages.Count; i++)
            {
                var message = messages[i];
                var depth = Math.Max(0, message.Depth ?? 0);

                if (trail.Count > depth)
                {
                    trail.RemoveRange(depth, trail.Count - depth);
                }

                trail.Add(message.Path ?? string.Empty);

                if (string.IsNullOrWhiteSpace(message.Description))
                {
                    continue;
                }

                var where = string.Join(" > ", trail.Where((p, k) => p.Length > 0 && (k == 0 || p != trail[k - 1])));
                var line = (where.Length == 0 ? string.Empty : where + ": ") + message.Description;

                all.Add(line);

                // A parent error is only the summary of the errors below it - of those with a text, which get a line.
                var errorBelow = false;

                for (var j = i + 1; j < messages.Count && (messages[j].Depth ?? 0) > depth && !errorBelow; j++)
                {
                    errorBelow = IsError(messages[j]) && !string.IsNullOrWhiteSpace(messages[j].Description);
                }

                if (IsError(message) && !errorBelow)
                {
                    errors.Add(line);
                }
            }

            var lines = errors.Count > 0 ? errors : all;

            return lines.Count == 0
                ? "TIA Portal returned no message text"
                : string.Join(" | ", lines.Take(max)) + (lines.Count > max ? $" | ... ({lines.Count - max} more)" : string.Empty);
        }

        /// <summary>
        /// The safety part of a failed CompileBlock: the compiled blocks (or instance DBs of
        /// compiled FBs) that fail-safe blocks use. TIA Portal compiles them only together with
        /// the safety program, which the Writer leaves to the operator.
        /// </summary>
        public static string FailsafeCompileNote(IList<string> usedByFailsafe) =>
            usedByFailsafe.Count == 0
                ? string.Empty
                : $" SAFETY: the safety program uses {string.Join(", ", usedByFailsafe)} - TIA Portal compiles that only together with the safety program " +
                  "(safety password or login in TIA Portal). Compile in TIA Portal (Software, rebuild all), or CompileSoftware with allowFailsafe=true " +
                  "after the operator confirmed these blocks by name.";

        /// <summary>
        /// Walks the recursive CompilerResultMessage tree depth-first. Openness nests messages
        /// per object and then per detail, and the previous implementation discarded all of it
        /// in favour of CompilerResult.ToString().
        /// </summary>
        private static IEnumerable<CompileMessage> FlattenCompilerMessages(CompilerResultMessageComposition? messages, int depth)
        {
            if (messages == null)
            {
                yield break;
            }

            foreach (var message in messages)
            {
                if (message == null)
                {
                    continue;
                }

                yield return new CompileMessage
                {
                    Path = message.Path,
                    State = message.State.ToString(),
                    Description = message.Description,
                    ErrorCount = message.ErrorCount,
                    WarningCount = message.WarningCount,
                    Depth = depth
                };

                foreach (var child in FlattenCompilerMessages(message.Messages, depth + 1))
                {
                    yield return child;
                }
            }
        }

        #endregion
    }
}
