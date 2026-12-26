using System;
using System.Threading;

namespace Bubliklyuk
{
    internal static class OutputRouteChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            using (ManualResetEvent cancel = new ManualResetEvent(false))
            {
                string endpoint = "headphones";
                int attempts = 0;
                DictationRoute.Play(cancel, () => endpoint, id => id == "headphones" ? 7u : 2u,
                    delegate(uint id, Func<bool> changed)
                    {
                        if (++attempts == 1)
                        {
                            check(id == 7 && !changed(), "Uses headphones explicitly");
                            endpoint = "speakers";
                            check(changed(), "Output changed during speech");
                            return false;
                        }
                        check(id == 2 && !changed(), "Resumes on speakers");
                        return true;
                    });
                check(attempts == 2, "One restart after output change");

                attempts = 0;
                endpoint = "usb";
                DictationRoute.Play(cancel, () => endpoint, id => 0u,
                    delegate(uint id, Func<bool> changed)
                    {
                        if (++attempts == 1)
                        {
                            endpoint = "hdmi";
                            check(changed(), "Reused wave index with different endpoint");
                            throw new InvalidOperationException("Simulated unplug during driver call");
                        }
                        check(endpoint == "hdmi" && !changed(), "Recovered after driver error");
                        return true;
                    });
                check(attempts == 2, "Same request recovers from unplug");

                int polls = 0;
                DictationRoute.Play(cancel, () => ++polls == 1 ? null : "returned",
                    id => id == null ? (uint?)null : 4u,
                    delegate(uint id, Func<bool> changed) { check(id == 4, "Wait for valid output"); return true; });
                check(polls == 2, "Recovered without a second request");
                DictationRoute.Play(cancel, () => { cancel.Set(); return null; }, id => null,
                    delegate { throw new Exception("Never play while disconnected"); });
                check(cancel.WaitOne(0), "Cancellation stops recovery");
            }
        }
    }
}
