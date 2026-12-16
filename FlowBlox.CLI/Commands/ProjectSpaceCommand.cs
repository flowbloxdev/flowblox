using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FlowBlox.CLI.Options;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Projects;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace FlowBlox.CLI.Commands;

internal static class ProjectSpaceCommand
{
    public static int Run(ProjectSpaceOptions options)
    {
        try
        {
            return ExecuteAsync(options).GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Project Space command failed.", exception);
            var requestFailure = exception as ProjectSpaceRequestException;
            Console.Error.WriteLine(JsonConvert.SerializeObject(new
            {
                Error = exception.Message,
                ErrorCode = requestFailure?.ErrorCode,
                Revision = requestFailure?.Revision,
                UpdatedAt = requestFailure?.UpdatedAt
            }));
            return exception is UnauthorizedAccessException ? 3 : exception is ArgumentException ? 2 : 1;
        }
    }

    private static async Task<int> ExecuteAsync(ProjectSpaceOptions options)
    {
        if ((options.List ? 1 : 0) + (options.Download != null ? 1 : 0)
            + (options.Upload != null ? 1 : 0) + (options.Reload != null ? 1 : 0)
            + (options.Status != null ? 1 : 0) != 1)
            throw new ArgumentException("Specify exactly one Project Space command. Use project-space --help for usage.");
        if (options.Query != null && !options.List || options.Directory != null && options.Download == null
            || options.Mine && !options.List || options.Mine && options.Private
            || options.Overwrite && options.Download == null && options.Reload == null || options.New && options.Upload == null
            || options.Description != null && options.Upload == null || options.Visibility != null && options.Upload == null
            || options.Classification != null && options.Upload == null && !options.List)
            throw new ArgumentException("An option does not apply to the selected command. Use project-space --help for usage.");
        if (options.Reload != null && !options.Overwrite)
            throw new ArgumentException("Reload discards local project changes. Pass --overwrite to confirm replacement.");

        FbProjectVisibility? visibility = null;
        if (options.Visibility != null)
        {
            visibility = options.Visibility.ToLowerInvariant() switch
            {
                "private" => FbProjectVisibility.Private,
                "public" => FbProjectVisibility.Public,
                _ => throw new ArgumentException("--visibility must be private or public.")
            };
        }

        var configuration = FlowBloxOptions.GetOptionInstance();
        var endpoint = configuration.GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value;
        var token = string.Empty;
        if (options.Private || options.Mine || options.Upload != null)
        {
            await new FlowBloxAutoLoginExecutor().TryAutoLoginAsync().ConfigureAwait(false);
            token = FlowBloxAccountManager.Instance.GetUserToken(endpoint);
            if (string.IsNullOrWhiteSpace(token) || !FlowBloxAccountManager.Instance.IsLoggedInFor(endpoint))
                throw new UnauthorizedAccessException("Sign in to FlowBlox with Remember credentials enabled for the configured Project Space endpoint, then retry. Public listing and downloads do not require sign-in.");
        }

        var tools = new ProjectSpaceTools(new FlowBloxWebApiService(endpoint), token);
        object result;
        if (options.List)
        {
            result = (await tools.ListAsync(options.Private, options.Query ?? string.Empty, options.Mine, options.Classification).ConfigureAwait(false))
                .Select(project => new { ProjectSpaceGuid = project.Guid, project.Name, project.Description, project.Visibility, project.Classification, project.Revision, project.UpdatedAt })
                .ToList();
        }
        else if (options.Download != null)
        {
            var directory = options.Directory ?? configuration.GetOption(OptionsConstants.PathsProjectDir).Value;
            result = await tools.DownloadAsync(options.Download, Path.GetFullPath(directory), options.Overwrite).ConfigureAwait(false);
        }
        else if (options.Status != null)
        {
            result = await tools.StatusAsync(options.Status).ConfigureAwait(false);
        }
        else if (options.Reload != null)
        {
            result = await tools.ReloadAsync(options.Reload, options.Overwrite).ConfigureAwait(false);
        }
        else
        {
            result = await tools.UploadAsync(options.Upload, options.New, options.Description, visibility, options.Classification).ConfigureAwait(false);
        }
        Console.Out.WriteLine(JsonConvert.SerializeObject(result, Formatting.Indented, new StringEnumConverter()));
        return result is ProjectSpaceStatusResult status && status.RemoteCheckSucceeded == false ? 1 : 0;
    }
}
