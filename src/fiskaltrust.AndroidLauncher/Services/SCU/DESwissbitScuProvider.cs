using System;
using System.IO;
using System.Linq;
using Android.App;
using AndroidX.Core.Content;
using fiskaltrust.AndroidLauncher.Exceptions;
using fiskaltrust.AndroidLauncher.Extensions;
using fiskaltrust.ifPOS.v1.de;
using fiskaltrust.Middleware.SCU.DE.Swissbit.Extensions;
using fiskaltrust.storage.serialization.V0;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace fiskaltrust.AndroidLauncher.Services.SCU
{
    class DESwissbitScuProvider : IDESSCDProvider
    {
        public IDESSCD CreateSCU(string workingDir, PackageConfiguration scuConfiguration, Guid ftCashBoxId, bool isSandbox, LogLevel logLevel)
        {
            var dir = InitializeTseAsync();
            scuConfiguration.Configuration["servicefolder"] = workingDir;
            scuConfiguration.Configuration["devicePath"] = dir;

            // The generic Swissbit ScuBootstrapper copies libWormAPI.so from a "runtimesv2" folder next to the assembly, which does not exist
            // on Android. The library is packaged as a native library of the APK instead (see the csproj), so only register the services.
            var serviceCollection = new ServiceCollection();
            serviceCollection.AddLogProviders(logLevel);
            serviceCollection.AddAppInsights(Helpers.Configuration.GetAppInsightsInstrumentationKey(isSandbox), "fiskaltrust.Middleware.SCU.DE.Swissbit", ftCashBoxId);

            serviceCollection.AddSwissbitScuServices(scuConfiguration.Configuration);
            return serviceCollection.BuildServiceProvider().GetRequiredService<IDESSCD>();
        }

        private string InitializeTseAsync()
        {
            var dirs = ContextCompat.GetExternalFilesDirs(Android.App.Application.Context, null).Select(x => x.AbsolutePath);

            foreach (var dir in dirs)
            {
                // The TSE only maps its files into a folder after a remount; empty leftovers (e.g. from another app using the TSE) make worm_init crash natively,
                // and an empty TSE_COMM.DAT makes every command fail with WORM_ERROR_INVALID_RESPONSE
                if (IsMappedTseFile(dir, "TSE_INFO.DAT") && IsMappedTseFile(dir, "TSE_COMM.DAT"))
                {
                    return dir;
                }

                var triggerFile = Path.Combine(dir, ".SwissbitWorm");
                if (File.Exists(triggerFile))
                    File.Delete(triggerFile);

                File.Create(triggerFile).Dispose();
            }

            throw new RemountRequiredException("First call to an uninitialized TSE; please either remount the SD card, or restart your device.");
        }

        private static bool IsMappedTseFile(string dir, string fileName)
        {
            var file = new FileInfo(Path.Combine(dir, fileName));
            return file.Exists && file.Length > 0;
        }
    }
}