# 015 - Native component assistant rail

Native PropertyWindow now hosts ComponentAssistantView beside its existing editor. The original
shared assistant model, native chat control and property transaction remain the source of behavior.
Only the WPF rail presentation, dispatcher and child-window calls are replaced.

The rail is available only for editable, deep-copied, attached FlowBlox components, excluding
reactive-object-only scopes. Creating a chat captures the current working copy and registry.
Its validity predicate requires that exact active transaction. Apply closes the old context and
creates a chat for the new working copy; closing disposes the chat and invalidates its context.
Detached configuration windows never recursively offer component assistants.

Expansion retains the conversation, restores the collapsed width and allows resizing the 400 DIP
panel down to 360 DIP. Screen working areas are pixel coordinates; convert their width through
screen scaling when clamping the DIP window width. Keep position calculations in pixels.
The rail uses existing shared assistant SVGs and the central LightBlue toggle interaction styles.

Assistant busy state disables the editor, footer and component action bar, blocks direct commit and
prevents closing the transaction during an active operation. This is separate from runtime read-only
policy. Configuration and diagnostics are native children centered on the current PropertyWindow;
existing configuration storage and diagnostic models are reused.

## Windows evidence

Eight assertions in one offline transaction workflow cover expansion, retained conversation,
background tool dispatch while detached settings are open, local-only edits, owned diagnostics,
Apply/context renewal, disposal and read-only rail exclusion. It calls the real DefaultToolApi with
a synthetic FormatFlowBlock; no paid provider or network service is required. Screenshots and report:
`TestResults/native-component-final-component-assistant`.

Affected regression workflows pass: TestDefinition 9, native properties 90 and execution 8.
The busy-state wiring still needs an end-to-end running assistant acceptance scenario; the offline
tool call does not set Chat.IsBusy and must not be reported as proof of that state transition.
Quick-start guidance and component setup popups now use the native path in [016](016-popup-guidance.md).
Explanation continuation remains a separate next port gate.
