#:property PublishAot=false
#:property Nullable=enable

using System.Diagnostics;

/// <summary>
/// ビルド確認、コミット、プッシュ、GitHub Pagesの有効化、公開完了の待機までを行います。
/// 使い方: dotnet run deploy.cs -- [--repo リポジトリ名] [--message コミットメッセージ]
/// </summary>
internal static class DeployScript
{
    private const string BranchName = "master";
    private const string WorkflowFile = "deploy.yml";
    private const string DefaultRepositoryName = "IchimonItto";
    private const string PagesEndpoint = "repos/{owner}/{repo}/pages";
    private const int RunPollingCount = 30;

    private static readonly TimeSpan RunPollingInterval = TimeSpan.FromSeconds(2);

    private static readonly string RootDirectory =
        AppContext.GetData("EntryPointFileDirectoryPath") as string ?? Directory.GetCurrentDirectory();

    public static async Task<int> Main(string[] args)
    {
        try
        {
            var repositoryName = GetOption(args, "--repo") ?? DefaultRepositoryName;
            var message = GetOption(args, "--message") ?? $"Update {DateTime.Now:yyyy-MM-dd HH:mm}";

            await DeployAsync(repositoryName, message);
            return 0;
        }
        catch (DeployException exception)
        {
            Console.Error.WriteLine($"中止しました: {exception.Message}");
            return 1;
        }
    }

    private static async Task DeployAsync(string repositoryName, string message)
    {
        await RequireAsync("gh", ["auth", "status"], "GitHub CLIにログインしていません。gh auth login を実行してください。");

        WriteStep("ビルドを確認しています");
        await RequireAsync("dotnet", ["build", "IchimonItto/IchimonItto.csproj", "-c", "Release"], "ビルドに失敗しました。");

        WriteStep("変更をコミットしています");
        await PrepareRepositoryAsync();
        await CommitAsync(message);

        var hasRemote = (await CaptureAsync("git", ["remote", "get-url", "origin"])).IsSuccess;

        if (!hasRemote)
        {
            await ConnectRepositoryAsync(repositoryName);
        }

        var previousRunId = await GetLatestRunIdAsync();

        WriteStep("GitHubへプッシュしています");
        var isUpToDate = await IsPushedAsync();
        await RequireAsync(
            "git",
            ["push", "-u", "origin", BranchName],
            "プッシュに失敗しました。workflow権限の不足が原因の場合は gh auth refresh -s workflow を実行してください。");

        await EnablePagesAsync();

        if (isUpToDate)
        {
            await RequireAsync(
                "gh",
                ["workflow", "run", WorkflowFile, "--ref", BranchName],
                "デプロイを開始できませんでした。");
        }

        WriteStep("公開が終わるのを待っています");
        var runId = await WaitForNewRunAsync(previousRunId);
        await RequireAsync(
            "gh",
            ["run", "watch", runId, "--exit-status"],
            $"デプロイに失敗しました。gh run view {runId} --log-failed で原因を確認できます。");

        var url = await CaptureAsync("gh", ["api", PagesEndpoint, "--jq", ".html_url"]);
        WriteStep($"公開しました: {url.Output}");
    }

    private static async Task PrepareRepositoryAsync()
    {
        // 別のリポジトリの内側に置かれていると、.githubが認識されません。
        var prefix = await CaptureAsync("git", ["rev-parse", "--show-prefix"]);

        if (!prefix.IsSuccess)
        {
            await RequireAsync("git", ["init", "-b", BranchName], "Gitリポジトリを初期化できませんでした。");
            return;
        }

        if (prefix.Output.Length > 0)
        {
            throw new DeployException("別のGitリポジトリの中に置かれています。独立したフォルダへ移してください。");
        }

        var branch = await CaptureAsync("git", ["symbolic-ref", "--short", "HEAD"]);

        if (branch.Output != BranchName)
        {
            throw new DeployException($"{BranchName} ブランチに切り替えてから実行してください。");
        }
    }

    private static async Task CommitAsync(string message)
    {
        await RequireAsync("git", ["add", "-A"], "変更をステージできませんでした。");
        var status = await CaptureAsync("git", ["status", "--porcelain"]);

        if (status.Output.Length > 0)
        {
            await RequireAsync("git", ["commit", "-m", message], "コミットに失敗しました。");
        }
    }

    private static async Task ConnectRepositoryAsync(string repositoryName)
    {
        var url = await CaptureAsync("gh", ["repo", "view", repositoryName, "--json", "url", "--jq", ".url"]);

        if (!url.IsSuccess)
        {
            WriteStep($"公開リポジトリ {repositoryName} を作成しています");
            await RequireAsync(
                "gh",
                ["repo", "create", repositoryName, "--public", "--source", ".", "--remote", "origin"],
                "リポジトリを作成できませんでした。");
            return;
        }

        WriteStep($"{url.Output} に接続しています");
        await RequireAsync("git", ["remote", "add", "origin", $"{url.Output}.git"], "リポジトリに接続できませんでした。");
        await RequireAsync("git", ["fetch", "origin"], "リポジトリの内容を取得できませんでした。");

        // GitHub上でREADMEなどを作ってある場合は、その履歴を残したまま合流させます。
        var hasRemoteBranch = (await CaptureAsync("git", ["rev-parse", "--verify", $"origin/{BranchName}"])).IsSuccess;

        if (hasRemoteBranch)
        {
            await RequireAsync(
                "git",
                ["merge", $"origin/{BranchName}", "--allow-unrelated-histories", "-X", "ours", "--no-edit"],
                "GitHub上の内容と合流できませんでした。");
        }
    }

    private static async Task<bool> IsPushedAsync()
    {
        var local = await CaptureAsync("git", ["rev-parse", "HEAD"]);
        var remote = await CaptureAsync("git", ["ls-remote", "origin", $"refs/heads/{BranchName}"]);
        return remote.IsSuccess && remote.Output.StartsWith(local.Output, StringComparison.Ordinal);
    }

    private static async Task EnablePagesAsync()
    {
        var buildType = await CaptureAsync("gh", ["api", PagesEndpoint, "--jq", ".build_type"]);

        if (buildType.IsSuccess && buildType.Output == "workflow")
        {
            return;
        }

        WriteStep("GitHub Pagesを有効にしています");
        var method = buildType.IsSuccess ? "PUT" : "POST";
        await RequireAsync(
            "gh",
            ["api", "-X", method, PagesEndpoint, "-f", "build_type=workflow", "--silent"],
            "GitHub Pagesを有効にできませんでした。無料プランではリポジトリを公開（Public）にする必要があります。");
    }

    private static async Task<string> GetLatestRunIdAsync()
    {
        var result = await CaptureAsync(
            "gh",
            ["run", "list", "--workflow", WorkflowFile, "--limit", "1", "--json", "databaseId", "--jq", ".[0].databaseId // \"\""]);
        return result.IsSuccess ? result.Output : string.Empty;
    }

    private static async Task<string> WaitForNewRunAsync(string previousRunId)
    {
        for (var i = 0; i < RunPollingCount; i++)
        {
            var runId = await GetLatestRunIdAsync();

            if (runId.Length > 0 && runId != previousRunId)
            {
                return runId;
            }

            await Task.Delay(RunPollingInterval);
        }

        throw new DeployException("デプロイの開始を確認できませんでした。リポジトリの Actions タブを確認してください。");
    }

    private static async Task RequireAsync(string fileName, IReadOnlyList<string> arguments, string errorMessage)
    {
        using var process = StartProcess(fileName, arguments, false);
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new DeployException(errorMessage);
        }
    }

    private static async Task<CommandResult> CaptureAsync(string fileName, IReadOnlyList<string> arguments)
    {
        using var process = StartProcess(fileName, arguments, true);
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await Task.WhenAll(outputTask, errorTask, process.WaitForExitAsync());
        return new CommandResult(process.ExitCode == 0, outputTask.Result.Trim());
    }

    private static Process StartProcess(string fileName, IReadOnlyList<string> arguments, bool isCaptured)
    {
        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = RootDirectory,
            RedirectStandardOutput = isCaptured,
            RedirectStandardError = isCaptured,
        };

        try
        {
            return Process.Start(startInfo) ?? throw new DeployException($"{fileName} を起動できませんでした。");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new DeployException($"{fileName} が見つかりません。インストールしてから実行してください。");
        }
    }

    private static string? GetOption(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);

        if (index < 0)
        {
            return null;
        }

        return index + 1 < args.Length
            ? args[index + 1]
            : throw new DeployException($"{name} の値を指定してください。");
    }

    private static void WriteStep(string text)
    {
        Console.WriteLine();
        Console.WriteLine($"■ {text}");
    }
}

internal sealed record CommandResult(bool IsSuccess, string Output);

internal sealed class DeployException(string message) : Exception(message);
