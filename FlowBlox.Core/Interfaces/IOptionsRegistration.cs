using FlowBlox.Core.Models.Components;

namespace FlowBlox.Core.Interfaces
{
    public interface IOptionsRegistration
    {
        /// <summary>
        /// Runs after option defaults have been merged, allowing registrations to persist initialization.
        /// Uses the supplied instance because singleton construction may still be in progress.
        /// </summary>
        public void OptionsInitialized(FlowBlox.Core.Util.FlowBloxOptions options)
        {
        }

        public void OptionsInit(List<OptionElement> defaults, List<OptionElement> currentOptions);
    }
}
