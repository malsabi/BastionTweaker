using Bastion.Core.Enums;
using Bastion.Core.Interfaces;
using Bastion.Core.Models;

namespace Bastion.Core.Services;

/// <summary>
/// Finds what holds a file or folder and acts on it: asks an app to close, ends a process
/// after the user confirmed, stops a service through the service manager, deletes the path
/// or queues it for deletion at the next sign-in.
///
/// Every path rule is judged on the final path Windows resolves, and judged again just
/// before deleting. Every process rule (critical process, antivirus, Bastion) is judged
/// again at the moment of the action, together with a check that the process kept open
/// when it was listed still has the same image path and start time.
/// </summary>
public sealed class UnlockManager
{
    #region Static Fields
    private static readonly TimeSpan closeWait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan endWait = TimeSpan.FromSeconds(3);
    #endregion

    #region Fields
    private readonly IHolderFinder finder;
    private readonly IUnlockFileSystem fileSystem;
    private readonly UnlockPolicy policy;
    private readonly ServiceManager services;
    private readonly IPendingDeleteStore pendingDeletes;
    private readonly IUnlockJournal journal;
    private readonly IInstallLocation installLocation;
    private readonly TimeProvider timeProvider;
    #endregion

    #region Properties
    /// <summary>
    /// Deleting at the next restart needs the installed sign-in task.
    /// </summary>
    public bool CanDeleteAtRestart
    {
        get
        {
            return installLocation.IsInstalled();
        }
    }
    #endregion

    public UnlockManager(IHolderFinder finder, IUnlockFileSystem fileSystem, UnlockPolicy policy, ServiceManager services, IPendingDeleteStore pendingDeletes, IUnlockJournal journal, IInstallLocation installLocation, TimeProvider timeProvider)
    {
        this.finder = finder;
        this.fileSystem = fileSystem;
        this.policy = policy;
        this.services = services;
        this.pendingDeletes = pendingDeletes;
        this.journal = journal;
        this.installLocation = installLocation;
        this.timeProvider = timeProvider;
    }

    #region Public Methods
    public async Task<UnlockInspection> InspectAsync(string path, CancellationToken cancellationToken)
    {
        string fullPath = Path.GetFullPath(path);
        string? finalPath = fileSystem.ResolveFinalPath(fullPath);

        if (finalPath == null)
            return new UnlockInspection { Path = fullPath, FinalPath = fullPath, Refusal = new UnlockRefusal(UnlockRefusalReason.NotFound, fullPath) };

        bool isFolder = fileSystem.IsFolder(finalPath);
        UnlockRefusal? refusal = policy.CheckPath(fullPath, finalPath);

        if (refusal != null)
            return new UnlockInspection { Path = fullPath, FinalPath = finalPath, IsFolder = isFolder, Refusal = refusal };

        IReadOnlyList<IHeldProcess> holders = await finder.FindAsync(finalPath, isFolder, cancellationToken);
        return new UnlockInspection { Path = fullPath, FinalPath = finalPath, IsFolder = isFolder, Holders = holders };
    }

    /// <summary>
    /// The reason Bastion will not act on this holder, judged now.
    /// </summary>
    public UnlockRefusal? CheckHolder(IHeldProcess holder)
    {
        UnlockRefusal? refusal = policy.CheckProcess(holder);

        if (refusal != null)
            return refusal;

        return holder.IsSameProcess() ? null : new UnlockRefusal(UnlockRefusalReason.ProcessChanged, holder.Name);
    }

    public async Task<UnlockOutcome> CloseAppAsync(IHeldProcess holder, CancellationToken cancellationToken)
    {
        UnlockRefusal? refusal = holder.Kind == HolderKind.Service ? new UnlockRefusal(UnlockRefusalReason.WindowsService, holder.Name) : CheckHolder(holder);

        if (refusal != null)
            return new UnlockOutcome(UnlockActionResult.Refused, refusal, null);

        if (!holder.RequestClose())
            return new UnlockOutcome(UnlockActionResult.Failed, null, null);

        bool exited = await holder.WaitForExitAsync(closeWait, cancellationToken);

        if (!exited)
            return new UnlockOutcome(UnlockActionResult.StillRunning, null, null);

        Journal(UnlockChangeKind.ClosedApp, holder.Name, holder.ImagePath);
        return new UnlockOutcome(UnlockActionResult.Done, null, null);
    }

    /// <summary>
    /// Ends the process at once. The caller has confirmed with the user, naming the app and
    /// warning about unsaved work. Services are never ended.
    /// </summary>
    public async Task<UnlockOutcome> EndProcessAsync(IHeldProcess holder, CancellationToken cancellationToken)
    {
        UnlockRefusal? refusal = holder.Kind == HolderKind.Service ? new UnlockRefusal(UnlockRefusalReason.WindowsService, holder.Name) : CheckHolder(holder);

        if (refusal != null)
            return new UnlockOutcome(UnlockActionResult.Refused, refusal, null);

        try
        {
            holder.Terminate();
        }
        catch (InvalidOperationException exception)
        {
            return new UnlockOutcome(UnlockActionResult.Failed, null, exception.Message);
        }

        await holder.WaitForExitAsync(endWait, cancellationToken);
        Journal(UnlockChangeKind.EndedProcess, holder.Name, holder.ImagePath);
        return new UnlockOutcome(UnlockActionResult.Done, null, null);
    }

    /// <summary>
    /// Stops a service through the service manager, which refuses Windows services and
    /// services a running service needs, and journals the change so History can start it
    /// again.
    /// </summary>
    public async Task<UnlockOutcome> StopServiceAsync(IHeldProcess holder, CancellationToken cancellationToken)
    {
        if (holder.Kind != HolderKind.Service || holder.ServiceName == null)
            return new UnlockOutcome(UnlockActionResult.Failed, null, null);

        UnlockRefusal? refusal = policy.CheckProcess(holder);

        if (refusal != null && refusal.Reason != UnlockRefusalReason.NoAccess)
            return new UnlockOutcome(UnlockActionResult.Refused, refusal, null);

        ServiceChangeOutcome outcome = await services.StopAsync(holder.ServiceName, cancellationToken);

        return outcome.Result switch
        {
            ServiceChangeResult.Changed or ServiceChangeResult.Unchanged => new UnlockOutcome(UnlockActionResult.Done, null, null),
            ServiceChangeResult.WindowsService => new UnlockOutcome(UnlockActionResult.Refused, new UnlockRefusal(UnlockRefusalReason.WindowsService, holder.Name), null),
            ServiceChangeResult.NeededByRunningService => new UnlockOutcome(UnlockActionResult.Refused, null, outcome.Detail),
            _ => new UnlockOutcome(UnlockActionResult.Failed, null, outcome.Detail)
        };
    }

    /// <summary>
    /// Deletes the path with the cleaner's deleter after judging it once more. It can't be undone.
    /// </summary>
    public UnlockOutcome Delete(string path)
    {
        UnlockRefusal? refusal = CheckPathNow(path);

        if (refusal != null)
            return new UnlockOutcome(UnlockActionResult.Refused, refusal, null);

        string? failure = fileSystem.Delete(Path.GetFullPath(path));

        if (failure != null)
            return new UnlockOutcome(UnlockActionResult.Failed, null, failure);

        Journal(UnlockChangeKind.Deleted, Path.GetFullPath(path), null);
        return new UnlockOutcome(UnlockActionResult.Done, null, null);
    }

    /// <summary>
    /// Queues the path in Bastion's trusted data folder for the installed sign-in task. Not
    /// offered when Bastion is not installed.
    /// </summary>
    public UnlockOutcome DeleteAtRestart(string path)
    {
        if (!installLocation.IsInstalled())
            return new UnlockOutcome(UnlockActionResult.Refused, null, null);

        UnlockRefusal? refusal = CheckPathNow(path);

        if (refusal != null)
            return new UnlockOutcome(UnlockActionResult.Refused, refusal, null);

        string fullPath = Path.GetFullPath(path);
        pendingDeletes.Add(new PendingDelete { Id = Guid.NewGuid().ToString("N"), Path = fullPath, RequestedAt = timeProvider.GetUtcNow() });
        Journal(UnlockChangeKind.DeleteScheduled, fullPath, null);
        return new UnlockOutcome(UnlockActionResult.Done, null, null);
    }

    /// <summary>
    /// Run by the installed sign-in task: deletes each queued path with every rule judged
    /// again, and takes it off the queue whatever happens.
    /// </summary>
    public int DeletePending()
    {
        int deleted = 0;

        foreach (PendingDelete pending in pendingDeletes.ReadAll())
        {
            pendingDeletes.Remove(pending.Id);

            if (CheckPathNow(pending.Path) != null)
                continue;

            if (fileSystem.Delete(pending.Path) != null)
                continue;

            Journal(UnlockChangeKind.DeletedAtSignIn, pending.Path, null);
            deleted++;
        }

        return deleted;
    }

    public IReadOnlyList<UnlockChange> ReadChanges()
    {
        return journal.ReadAll();
    }
    #endregion

    #region Private Methods
    private UnlockRefusal? CheckPathNow(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string? finalPath = fileSystem.ResolveFinalPath(fullPath);

        if (finalPath == null)
            return new UnlockRefusal(UnlockRefusalReason.NotFound, fullPath);

        return policy.CheckPath(fullPath, finalPath);
    }

    private void Journal(UnlockChangeKind kind, string subject, string? detail)
    {
        journal.Write(new UnlockChange { Id = Guid.NewGuid().ToString("N"), Kind = kind, Subject = subject, Detail = detail, ChangedAt = timeProvider.GetUtcNow() });
    }
    #endregion
}
