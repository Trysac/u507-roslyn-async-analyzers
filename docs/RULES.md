# Rules

## ASY001: do not block on tasks

Reported on the member name for `task.Result`, `task.Wait()` and `task.GetAwaiter().GetResult()` when the receiver is a `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>` (also after `ConfigureAwait`). Severity: warning.

```csharp
int value = task.Result;   // ASY001 on Result
```

Code fix: inside an `async` method, `task.Result` becomes `await task`.

## ASY002: avoid async void

Reported on the method or local function name, or on the `async` keyword of a lambda or anonymous method converted to a void-returning delegate. Methods with the signature `(object sender, EventArgs e)` or with a parameter type derived from `EventArgs` are accepted. Severity: warning.

```csharp
async void Save() { }                    // ASY002
Action a = async () => { };              // ASY002
Func<Task> f = async () => { };          // accepted
```

## ASY003: await tasks with ConfigureAwait

Reported on the `await` keyword when a task is awaited without `ConfigureAwait`. Disabled by default; enable it with:

```
[*.cs]
dotnet_diagnostic.ASY003.severity = warning
```

`await task.ConfigureAwait(false)` and `await Task.Yield()` are accepted.
