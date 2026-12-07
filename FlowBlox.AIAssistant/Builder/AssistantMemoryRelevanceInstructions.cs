namespace FlowBlox.AIAssistant.Builder;

internal static class AssistantMemoryRelevanceInstructions
{
    public const string Content = """
        - Prioritize active goals, explicit user constraints and preferences, unresolved work, and decisions with continuing impact.
          Relevance takes precedence over recency: old unresolved work remains important; recent completed side tasks may be compressed.
        - Multiple goals and tasks may remain open in parallel. The current task is a focus hint, not an exhaustive task list or a replacement
          for earlier goals. Preserve other open work until the source history establishes completion, cancellation or explicit supersession.
        - Preserve exact identifiers, paths, configured values, errors and diagnostic IDs needed to resume active work, together with
          unresolved questions, verification status and the next step. Never turn planned or unverified work into completed facts.
        - Condense completed or unrelated work to brief outcomes, essential reasons and lessons that prevent repeating known mistakes.
          Preserve meaningful decision history, but remove superseded intermediate state, repetitive exploration and incidental layout details.
        - Keep task-specific learned behavior when it affects future decisions. Do not retain exhaustive property catalogs, raw output
          or static schemas merely for completeness; refer to guaranteed available retained content without duplicating it.
        - Keep each fact once, use concise grouped bullets, and reduce less relevant detail first to respect the requested output budget.
          Do not truncate sentences or omit essential active work merely to meet the budget. Do not invent missing facts.
        """;
}
