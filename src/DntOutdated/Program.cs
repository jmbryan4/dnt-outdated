using DntOutdated;

using var stdout = Console.OpenStandardOutput();
return await App.RunAsync(ToolStore.DefaultPath(), App.CreateHandler(), stdout, Console.Error);
