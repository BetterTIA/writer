using Microsoft.Extensions.Logging;
using Siemens.Engineering.Compiler;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.Multiuser;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.ExternalSources;
using Siemens.Engineering.SW.Tags;
using Siemens.Engineering.SW.Types;
using Siemens.Engineering.SW.WatchAndForceTables;
using Siemens.Engineering.Safety;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security;
using System.Text.RegularExpressions;

namespace TiaMcpServer.Siemens
{
    public partial class Portal
    {
        #region software

        public PlcSoftware? GetPlcSoftware(string softwarePath)
        {
            _logger?.LogInformation($"Getting software by path: {softwarePath}");

            if (IsProjectNull())
            {
                return null;
            }

            var softwareContainer = GetSoftwareContainer(softwarePath);

            if (softwareContainer?.Software is PlcSoftware plcSoftware)
            {
                return plcSoftware;
            }

            return null;
        }

        /// <summary>
        /// Compiles the PLC software with ICompilable.Compile(), the only compile Openness V21
        /// offers: there is no 'rebuild all' and no compile option (checked against the V21
        /// PublicAPI). A safety program is compiled with it when it needs compiling, which TIA
        /// Portal allows only after the login with the safety password - never bypassed here.
        /// </summary>
        /// <returns>The compiler result, or null without a project.</returns>
        /// <exception cref="PortalException">The path names no PLC software, the safety login failed or the compile threw.</exception>
        public CompilerResult? CompileSoftware(string softwarePath, string password = "")
        {
            _logger?.LogInformation($"Compiling software by path: {softwarePath}");

            if (IsProjectNull())
            {
                return null; // "Error, no project";
            }

            var softwareContainer = GetSoftwareContainer(softwarePath);

            if (softwareContainer?.Software is not PlcSoftware plcSoftware)
            {
                throw new PortalException(PortalErrorCode.NotFound, $"No PLC software found at '{softwarePath}'. 'GetProjectTree' lists them.");
            }

            if (!string.IsNullOrEmpty(password))
            {
                var admin = (softwareContainer.Parent as DeviceItem)?.GetService<SafetyAdministration>();

                if (admin != null && !admin.IsLoggedOnToSafetyOfflineProgram)
                {
                    try
                    {
                        admin.LoginToSafetyOfflineProgram(new NetworkCredential("", password).SecurePassword);
                    }
                    catch (Exception ex)
                    {
                        throw new PortalException(PortalErrorCode.InvalidParams,
                            $"Login to the safety program of '{softwarePath}' failed ({ex.Message}); nothing was compiled. Check 'password'.", null, ex);
                    }
                }
            }

            try
            {
                return plcSoftware.GetService<ICompilable>().Compile();
            }
            catch (Exception ex)
            {
                throw new PortalException(PortalErrorCode.InvalidState, $"Compiling '{softwarePath}' threw: {ex.Message}", null, ex);
            }
        }

        /// <summary>
        /// What a compile of the whole PLC software will touch of the safety program, read before
        /// it runs: whether the PLC has one, whether the session is logged on to it, and the
        /// fail-safe blocks that are inconsistent now, plus the inconsistent standard blocks that
        /// fail-safe blocks use - what the compile compiles of the safety program, which changes
        /// it and its signature.
        /// </summary>
        public (bool SafetyProgram, bool LoggedOn, List<string> FailsafeInconsistent) SafetyBeforeCompile(string softwarePath)
        {
            return Operation.Run(_logger, nameof(SafetyBeforeCompile), PortalErrorCode.InvalidState,
                () =>
                {
                    LoadSafetyBlocks(softwarePath);

                    var loggedOn = false;

                    try
                    {
                        loggedOn = (GetSoftwareContainer(softwarePath)?.Parent as DeviceItem)?.GetService<SafetyAdministration>()?.IsLoggedOnToSafetyOfflineProgram ?? false;
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogDebug(ex, "Safety login state could not be read for {SoftwarePath}", softwarePath);
                    }

                    var blocks = GetBlocks(softwarePath);
                    var failsafe = blocks.Where(IsFailsafe).ToList();
                    var safetyProgram = _safetyBlocks.Count > 0 || failsafe.Count > 0;
                    var affected = failsafe.Where(b => !b.IsConsistent).Select(GetBlockPath).ToList();

                    if (safetyProgram)
                    {
                        // An inconsistent standard block the safety program uses (a DB it reads) makes the compile
                        // cover the safety program too - seen live: CompileBlock failed, only a rebuild helped.
                        var failsafeNames = new HashSet<string>(failsafe.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);

                        affected.AddRange(UsedByFailsafe(blocks.Where(b => !b.IsConsistent && !IsFailsafe(b)), failsafeNames));
                    }

                    return (safetyProgram, loggedOn, affected);
                },
                ("softwarePath", softwarePath));
        }

        /// <summary>
        /// The collective F-signature of the safety program (ProgramSignatures, CollectiveOfflineSignature)
        /// and the safety login, read before a compile for <see cref="FailsafeAfterCompile"/>. Never throws:
        /// a value that cannot be read is null; Safety is false only for a PLC without SafetyAdministration.
        /// LoggedOn is true also when no safety password is set (nothing then stops a compile of it).
        /// </summary>
        public (bool Safety, bool? LoggedOn, ulong? Signature) ReadFailsafeSignature(string softwarePath)
        {
            return Operation.Run<(bool Safety, bool? LoggedOn, ulong? Signature)>(_logger, nameof(ReadFailsafeSignature), PortalErrorCode.InvalidState, () =>
            {
                SafetyAdministration? admin;

                try
                {
                    admin = (GetSoftwareContainer(softwarePath)?.Parent as DeviceItem)?.GetService<SafetyAdministration>();
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "Safety administration could not be read for {SoftwarePath}", softwarePath);
                    return (true, null, null); // not knowing must not read as "no safety program"
                }

                if (admin == null)
                {
                    return (false, false, null);
                }

                bool? loggedOn = null;
                ulong? signature = null;

                try
                {
                    // Without a safety password TIA Portal compiles the safety program without a login.
                    loggedOn = admin.IsLoggedOnToSafetyOfflineProgram || !admin.IsSafetyOfflineProgramPasswordSet;
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "Safety login state could not be read for {SoftwarePath}", softwarePath);
                }

                try
                {
                    signature = admin.ProgramSignatures?.Signatures.Find(SafetySignatureType.CollectiveOfflineSignature)?.Value;
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "Collective F-signature could not be read for {SoftwarePath}", softwarePath);
                }

                return (true, loggedOn, signature);
            }, ("softwarePath", softwarePath));
        }

        /// <summary>
        /// What the compile did to the safety program: the F-signature from <paramref name="before"/>
        /// against the one now. Only when a signature cannot be read and the session is or may be
        /// logged on to the safety program, <paramref name="usedBy"/> (null = could not be read) names
        /// what of the compile fail-safe blocks use. Never throws.
        /// </summary>
        public FailsafeCompileNotice? FailsafeAfterCompile(string softwarePath, (bool Safety, bool? LoggedOn, ulong? Signature) before, Func<List<string>?> usedBy)
        {
            var after = ReadFailsafeSignature(softwarePath);
            var safety = before.Safety || after.Safety;
            bool? loggedOn = before.LoggedOn == true || after.LoggedOn == true ? true
                : before.LoggedOn == null || after.LoggedOn == null ? null : false;
            List<string>? users = null;

            if (safety && (before.Signature == null || after.Signature == null) && loggedOn != false)
            {
                try
                {
                    users = usedBy();
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "Fail-safe users could not be read for {SoftwarePath}", softwarePath);
                }
            }

            return FailsafeCompileNotice.From(safety, before.Signature, after.Signature, loggedOn, users);
        }

        /// <summary>
        /// The blocks among <paramref name="candidates"/> that fail-safe blocks use (a DB the
        /// safety program reads), as 'path (used by fail-safe F1, F2)', from the cross references.
        /// A block whose references cannot be read is listed as 'unknown' - not knowing must not
        /// read as "the safety program is not affected".
        /// </summary>
        private List<string> UsedByFailsafe(IEnumerable<PlcBlock> candidates, HashSet<string> failsafeNames)
        {
            var result = new List<string>();

            foreach (var block in candidates)
            {
                try
                {
                    var all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var source in block.GetService<global::Siemens.Engineering.CrossReference.CrossReferenceService>()?
                                 .GetCrossReferences(global::Siemens.Engineering.CrossReference.CrossReferenceFilter.AllObjects).Sources.ToList()
                             ?? new List<global::Siemens.Engineering.CrossReference.SourceObject>())
                    {
                        CollectReferences(source, all, new HashSet<string>());
                    }

                    var users = all.Where(failsafeNames.Contains).ToList();

                    if (users.Count > 0)
                    {
                        result.Add($"{GetBlockPath(block)} (used by fail-safe {string.Join(", ", users)})");
                    }
                }
                catch (Exception ex)
                {
                    result.Add($"{GetBlockPath(block)} (use by fail-safe blocks unknown: {ex.Message})");
                }
            }

            return result;
        }

        /// <summary>Paths of the blocks that are inconsistent right now, fail-safe ones marked.</summary>
        public List<string> InconsistentBlocks(string softwarePath) =>
            Operation.Run(_logger, nameof(InconsistentBlocks), PortalErrorCode.InvalidState, () => Inconsistent(softwarePath), ("softwarePath", softwarePath));

        #endregion

        #region get software container ...

        private SoftwareContainer? GetSoftwareContainer(string softwarePath)
        {
            if (_project == null)
            {
                return null;
            }

            string[] pathSegments = softwarePath.Split('/');
            int index = 0;

            if (index >= pathSegments.Length)
                return null;

            string segment = pathSegments[index];
            SoftwareContainer? softwareContainer = null;

            // in Devices
            if (_project.Devices != null)
            {
                softwareContainer = GetSoftwareContainerInDevices(_project.Devices, pathSegments, index);
                if (softwareContainer is not null)
                {
                    return softwareContainer;
                }
            }

            // in Groups
            if (_project.DeviceGroups != null)
            {
                softwareContainer = GetSoftwareContainerInGroups(_project.DeviceGroups, pathSegments, index);
                if (softwareContainer is not null)
                {
                    return softwareContainer;
                }
            }

            return null;
        }

        private SoftwareContainer? GetSoftwareContainerInDevices(DeviceComposition devices, string[] pathSegments, int index)
        {

            if (index >= pathSegments.Length)
                return null;

            string segment = pathSegments[index];
            string nextSegment = index + 1 < pathSegments.Length ? pathSegments[index + 1] : string.Empty;

            if (devices != null)
            {
                SoftwareContainer? softwareContainer = null;
                Device? device = null;
                DeviceItem? deviceItem = null;

                // a pc based plc has a Device.Name = 'PC-System_1' or something like that, which is visible in the TIA-Portal IDE
                // use segment to find device
                device = devices.FirstOrDefault(d => d.Name.Equals(segment, StringComparison.OrdinalIgnoreCase));
                if (device is not null)
                {
                    // then use next segment to find device item
                    deviceItem = device.DeviceItems.FirstOrDefault(di => di.Name.Equals(nextSegment, StringComparison.OrdinalIgnoreCase));
                    // but here we use next segment to find device item
                    softwareContainer = GetSoftwareContainerInDeviceItem(deviceItem, pathSegments, index + 1);
                    if (softwareContainer is not null)
                    {
                        return softwareContainer;
                    }
                }

                // a hardware plc has a Device.Name = 'S7-1500/ET200MP-Station_1' or something like that, which is not visible in the TIA-Portal IDE
                // ignored segment for Device.Name and use it for DeviceItem.Name
                deviceItem = devices
                    .SelectMany(d => d.DeviceItems)
                    .FirstOrDefault(di => di.Name.Equals(segment, StringComparison.OrdinalIgnoreCase));
                if (deviceItem is not null)
                {
                    return GetSoftwareContainerInDeviceItem(deviceItem, pathSegments, index);
                }

            }

            return null;
        }

        private SoftwareContainer? GetSoftwareContainerInGroups(DeviceUserGroupComposition groups, string[] pathSegments, int index)
        {
            if (index >= pathSegments.Length)
                return null;

            string segment = pathSegments[index];
            SoftwareContainer? softwareContainer = null;

            if (groups != null)
            {
                var group = groups.FirstOrDefault(g => g.Name.Equals(segment));
                if (group is not null)
                {
                    // when segment matched
                    softwareContainer = GetSoftwareContainerInDevices(group.Devices, pathSegments, index + 1);
                    if (softwareContainer is not null)
                    {
                        return softwareContainer;
                    }

                    return GetSoftwareContainerInGroups(group.Groups, pathSegments, index + 1);
                }
            }

            return null;
        }

        private SoftwareContainer? GetSoftwareContainerInDeviceItem(DeviceItem deviceItem, string[] pathSegments, int index)
        {
            if (deviceItem != null)
            {
                // when segment matched
                if (index == pathSegments.Length - 1)
                {
                    // get from DeviceItem
                    var softwareContainer = deviceItem.GetService<SoftwareContainer>();
                    if (softwareContainer != null)
                    {
                        return softwareContainer;
                    }
                }
            }

            return null;
        }

        #endregion
    }
}
