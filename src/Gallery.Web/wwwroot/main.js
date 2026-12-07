import { dotnet } from './_framework/dotnet.js';

try {
    const { getConfig, runMain } = await dotnet
        .withDiagnosticTracing(false)
        .create();

    const loading = document.getElementById('loading');
    if (loading) loading.remove();

    const config = getConfig();
    await runMain(config.mainAssemblyName, []);
} catch (err) {
    console.error('ApexUI Gallery.Web startup failed:', err);
}
