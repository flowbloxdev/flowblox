using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using FlowBlox.Core.Models.FlowBlocks;

namespace FlowBlox.Core.Models.Project;

/// <summary>
/// Resolves content-only links through the project's configured ExecuteProject blocks.
/// </summary>
public static class FlowBloxInputFileInheritance
{
    internal static void AttachToProject(FlowBloxProject project)
    {
        foreach (var inputFile in project.InputFiles ?? [])
        {
            if (inputFile != null)
                inputFile.OwnerProject = project;
        }
    }

    public static IEnumerable<ExecuteProjectFlowBlock> GetExecuteProjects(FlowBloxProject project)
    {
        var registered = project.FlowBloxRegistry.GetFlowBlocks().ToList();
        return (registered.Count > 0 ? registered : project.FlowBlocks ?? [])
            .OfType<ExecuteProjectFlowBlock>();
    }

    public static IReadOnlyList<FlowBloxInputFileSource> GetSources(FlowBloxProject project)
    {
        return GetExecuteProjects(project)
            .SelectMany(block => (block.GetReferencedProject(project)?.InputFiles ?? [])
                .Where(file => file.AllowInheritance)
                .Select(file => new FlowBloxInputFileSource
                {
                    ExecuteProject = block,
                    InputFile = file
                }))
            .ToList();
    }

    public static void Inherit(
        FlowBloxProject project,
        FlowBloxInputFile target,
        ExecuteProjectFlowBlock executeProject,
        string relativePath)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(executeProject);
        ValidateSource(project, executeProject);
        var source = FindSource(project, executeProject, relativePath);
        // Validate the complete chain before replacing existing content.
        GetContent(source, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        target.OwnerProject = project;
        target.InheritFromRelativePath = FlowBloxInputFileHelper.NormalizeRelativePath(relativePath);
        target.InheritFromExecuteProject = executeProject.Name;
    }

    public static void ValidateSource(FlowBloxProject project, ExecuteProjectFlowBlock executeProject)
    {
        if (executeProject != null && !GetExecuteProjects(project).Contains(executeProject))
            throw new InvalidOperationException("The input file source must be an ExecuteProject block in this project.");
    }

    public static byte[] GetContent(FlowBloxInputFile inputFile)
    {
        return GetContent(inputFile, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
    }

    private static byte[] GetContent(FlowBloxInputFile inputFile, HashSet<string> visited)
    {
        if (!inputFile.IsInherited)
            return inputFile.ContentBytes;

        var project = inputFile.OwnerProject
            ?? throw new InvalidOperationException("The inherited input file is not attached to a project.");
        var block = GetExecuteProjects(project)
            .SingleOrDefault(candidate => string.Equals(candidate.Name, inputFile.InheritFromExecuteProject, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException(
                $"ExecuteProject FlowBlock '{inputFile.InheritFromExecuteProject}' was not found in project '{project.ProjectName}'.");

        var key = block.BuildProjectCacheKey(project) + "|" + FlowBloxInputFileHelper.NormalizeRelativePath(inputFile.InheritFromRelativePath);
        if (!visited.Add(key))
            throw new InvalidOperationException("Circular input file inheritance detected.");

        var source = FindSource(project, block, inputFile.InheritFromRelativePath);
        return GetContent(source, visited);
    }

    private static FlowBloxInputFile FindSource(FlowBloxProject owner, ExecuteProjectFlowBlock block, string relativePath)
    {
        FlowBloxInputFileHelper.ValidateRelativePathOrThrow(relativePath);
        var project = block.GetReferencedProject(owner)
            ?? throw new InvalidOperationException($"Cannot load input file source project '{block.Name}'.");
        var normalized = FlowBloxInputFileHelper.NormalizeRelativePath(relativePath);
        return (project.InputFiles ?? []).SingleOrDefault(file => file.AllowInheritance && string.Equals(
            FlowBloxInputFileHelper.NormalizeRelativePath(file.RelativePath), normalized, StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException($"Input file '{normalized}' was not found in '{block.Name}'.", normalized);
    }
}
