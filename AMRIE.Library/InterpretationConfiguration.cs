using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AMRIE.Library
{
    /// <summary>
    /// Container and methods associated with the configuration for the interpretation engine.
    /// </summary>
    public class InterpretationConfiguration
    {

        public bool RoundHalfDilutions { get; set; } = true;
        public bool IncludeInterpretationComments { get; set; } = false;
        public bool UseIntrinsicResistanceRules { get; set; } = true;
        /// <summary>
        /// Gets or sets the list of enabled expert rule codes. A null value indicates all default rules are evaluated; an empty list disables all expert rules.
        /// </summary>
        public List<string> EnabledExpertInterpretationRules { get; set; }
        public long GuidelineYear { get; set; }
        /// <summary>
        /// Gets or sets the prioritized breakpoint types (e.g. Human, Animal, ECOFF). A null value indicates no filtering; all types are eligible.
        /// </summary>
        public List<string> PrioritizedBreakpointTypes { get; set; }
        /// <summary>
        /// Gets or sets the prioritized infection sites. A null value indicates no preference order; default order applies.
        /// </summary>
        public List<string> PrioritizedSitesOfInfection { get; set; }
        /// <summary>
        /// Gets or sets disabled infection sites. A null or empty list means all infection sites are enabled.
        /// </summary>
        public List<string> DisabledSitesOfInfection { get; set; }
        public bool HorizontalAntibioticResults { get; set; } = true;
        public string UserDefinedBreakpointsFile { get; set; }

        public List<Breakpoint> UserDefinedBreakpoints { get; set; } = [];

        public InterpretationConfiguration() { }

        private static readonly JsonSerializerOptions jsonSerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        /// <summary>
        /// Setup the configuration object.
        /// </summary>
        /// <param name="roundHalfDilutions"></param>
        /// <param name="includeInterpretationComments"></param>
        /// <param name="enabledExpertInterpretationRules"></param>
        /// <param name="guidelineYear"></param>
        /// <param name="prioritizedBreakpointTypes"></param>
        /// <param name="prioritizedSitesOfInfection"></param>
        /// <param name="disabledSitesOfInfection"></param>
        /// <param name="userDefinedBreakpointsFile"></param>
        public InterpretationConfiguration(bool roundHalfDilutions, bool includeInterpretationComments,
            List<string> enabledExpertInterpretationRules, long guidelineYear,
            List<string> prioritizedBreakpointTypes,
            List<string> prioritizedSitesOfInfection,
            List<string> disabledSitesOfInfection,
            string userDefinedBreakpointsFile)
        {
            RoundHalfDilutions = roundHalfDilutions;
            IncludeInterpretationComments = includeInterpretationComments;
            GuidelineYear = guidelineYear;

            // Leave these null when the lists are empty.
            if (enabledExpertInterpretationRules != null && enabledExpertInterpretationRules.Count != 0)
                EnabledExpertInterpretationRules = enabledExpertInterpretationRules;

            if (prioritizedBreakpointTypes != null && prioritizedBreakpointTypes.Count != 0)
                PrioritizedBreakpointTypes = prioritizedBreakpointTypes;

            if (prioritizedSitesOfInfection != null && prioritizedSitesOfInfection.Count != 0)
                PrioritizedSitesOfInfection = prioritizedSitesOfInfection;

            if (disabledSitesOfInfection != null && disabledSitesOfInfection.Count != 0)
                DisabledSitesOfInfection = disabledSitesOfInfection;

            UserDefinedBreakpointsFile = userDefinedBreakpointsFile;

            if (!string.IsNullOrWhiteSpace(UserDefinedBreakpointsFile) && File.Exists(UserDefinedBreakpointsFile))
                UserDefinedBreakpoints = Breakpoint.LoadBreakpoints(UserDefinedBreakpointsFile, true);

            UpdateSitesOfInfection();
        }

        /// <summary>
        /// Read a configuration JSON file into this container object.
        /// </summary>
        /// <param name="configFile"></param>
        /// <returns></returns>
        public static InterpretationConfiguration ReadConfiguration(string configFile)
        {
            string jsonString = File.ReadAllText(configFile);
            
            InterpretationConfiguration config = JsonSerializer.Deserialize<InterpretationConfiguration>(jsonString, jsonSerializerOptions)
                ?? new InterpretationConfiguration();

            if (config.EnabledExpertInterpretationRules != null && config.EnabledExpertInterpretationRules.Count == 0)
                config.EnabledExpertInterpretationRules = null;

            if (config.PrioritizedBreakpointTypes != null && config.PrioritizedBreakpointTypes.Count == 0)
                config.PrioritizedBreakpointTypes = null;

            if (config.PrioritizedSitesOfInfection != null && config.PrioritizedSitesOfInfection.Count == 0)
                config.PrioritizedSitesOfInfection = null;

            if (!string.IsNullOrWhiteSpace(config.UserDefinedBreakpointsFile))
            {
                string baseRoot = string.IsNullOrWhiteSpace(Constants.SystemRootPath)
                    ? System.AppDomain.CurrentDomain.BaseDirectory
                    : Constants.SystemRootPath;
                string resolvedBreakpointsFile = PathContainment.ResolveWithinDirectory(baseRoot, config.UserDefinedBreakpointsFile);
                if (File.Exists(resolvedBreakpointsFile))
                {
                    config.UserDefinedBreakpoints = Breakpoint.LoadBreakpoints(resolvedBreakpointsFile, true);
                }
            }

            config.UpdateSitesOfInfection();

            return config;
        }

        /// <summary>
        /// The default configuration options.
        /// </summary>
        /// <returns></returns>
        public static InterpretationConfiguration DefaultConfiguration()
        {
            List<string> defaultExpertInterpretationRules =
                [
                    ExpertInterpretationRule.RuleCodes.MRStaph,
                    ExpertInterpretationRule.RuleCodes.BLNAR,
                    ExpertInterpretationRule.RuleCodes.ICR
                ];

            List<string> defaultBreakpointTypes = [Breakpoint.BreakpointTypes.Human];

            // Generate an ordered list of the available sites of infection.
            List<string> defaultSitesOfInfection =
                [.. Constants.SitesOfInfection.DefaultOrder];

            return new InterpretationConfiguration(true, true, defaultExpertInterpretationRules,
                Constants.BreakpointTableRevisionYear, defaultBreakpointTypes, defaultSitesOfInfection, [], string.Empty);
        }

        /// <summary>
        /// Create a copy of this configuration.
        /// </summary>
        /// <returns></returns>
        public InterpretationConfiguration Clone()
        {
            return new InterpretationConfiguration
            {
                RoundHalfDilutions = RoundHalfDilutions,
                IncludeInterpretationComments = IncludeInterpretationComments,
                UseIntrinsicResistanceRules = UseIntrinsicResistanceRules,
                HorizontalAntibioticResults = HorizontalAntibioticResults,
                EnabledExpertInterpretationRules = EnabledExpertInterpretationRules == null ? null : [.. EnabledExpertInterpretationRules],
                GuidelineYear = GuidelineYear,
                PrioritizedBreakpointTypes = PrioritizedBreakpointTypes == null ? null : [.. PrioritizedBreakpointTypes],
                PrioritizedSitesOfInfection = PrioritizedSitesOfInfection == null ? null : [.. PrioritizedSitesOfInfection],
                DisabledSitesOfInfection = DisabledSitesOfInfection == null ? null : [.. DisabledSitesOfInfection],
                UserDefinedBreakpointsFile = UserDefinedBreakpointsFile,
                UserDefinedBreakpoints = UserDefinedBreakpoints == null ? [] : [.. UserDefinedBreakpoints]
            };
        }

        /// <summary>
        /// Makes sure that the DisabledSitesOfInfection are respected, and that new sites of infection are included.
        /// </summary>
        public void UpdateSitesOfInfection()
        {
            if (PrioritizedSitesOfInfection != null)
            {
                // Remove invalid sites of infection.
                PrioritizedSitesOfInfection =
                    [.. PrioritizedSitesOfInfection.Intersect(Constants.SitesOfInfection.DefaultOrder)];

                if (DisabledSitesOfInfection != null)
                {
                    // Remove invalid sites of infection from the disabled list.
                    DisabledSitesOfInfection =
                        [.. DisabledSitesOfInfection.Intersect(Constants.SitesOfInfection.DefaultOrder)];

                    // Append any new sites of infection.
                    PrioritizedSitesOfInfection =
                        [
                            .. PrioritizedSitesOfInfection,
                            .. Constants.SitesOfInfection.DefaultOrder.
                            Except(PrioritizedSitesOfInfection).
                            Except(DisabledSitesOfInfection),
                        ];
                }
                else
                {
                    // Append any new codes which aren't on the list. There is no disabled list.
                    PrioritizedSitesOfInfection =
                        [
                            .. PrioritizedSitesOfInfection,
                            .. Constants.SitesOfInfection.DefaultOrder.
                            Except(PrioritizedSitesOfInfection),
                        ];
                }
            }
        }
    }
}
