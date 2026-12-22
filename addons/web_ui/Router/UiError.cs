using System;

namespace GodotWebUi;

/// <summary>
/// A failure whose message is safe to show to the page as the reply error.
/// </summary>
/// <param name="message">The text sent back to the page.</param>
public sealed class UiError(string message) : Exception(message);
