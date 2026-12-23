using System;
using System.Collections.Generic;

namespace FlowBlox.Core.Models.Project
{
    public class FlowBloxProjectLocalData
    {
        /// <summary>
        /// Unique identifier of the project space.
        /// </summary>
        public string ProjectSpaceGuid { get; set; }
        public long? BaselineRevision { get; set; }
        public DateTime? BaselineUpdatedAt { get; set; }
        public string ProjectSpaceFingerprint { get; set; }
        public string FingerprintFormat { get; set; }
        public string LocalPublishedFingerprint { get; set; }
        public string ProjectFileHash { get; set; }
        public string DependenciesFileHash { get; set; }

        /// <summary>
        /// Local project space version.
        /// </summary>
        public int? ProjectSpaceVersion { get; set; }

        /// <summary>
        /// Endpoint URI of the project space backend service.
        /// </summary>
        public string ProjectSpaceEndpointUri { get; set; }

        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
        public Dictionary<string, ProjectSpaceDependencyOverride> ProjectSpaceDependencyOverrides { get; set; }

        /// <summary>
        /// Local values for user fields.
        /// Key = Field identifier, Value = Local value.
        /// </summary>
        public Dictionary<string, string> LocalUserFieldValues { get; set; } = new();
    }
}