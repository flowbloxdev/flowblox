using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models
{
    public class FbGetProjectContentResponse
    {
        public long? Revision { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public string Content { get; set; }
    }
}