using System;
using System.Linq;
using WashingVR.Quest;
using static WashingVR.Rendering.CabinetPalette;

namespace WashingVR.UI;

public sealed partial class OrbitHud
{
    float[] refreshRates = [];
    int rateLine, activeHz, selectedHz;
    float nextRateCheck;
    bool rateRejected;

    internal void RestoreRefreshRate()
    {
        // Keep the exact float supplied by OpenXR for the request, including fractional rates.
        refreshRates = Platform.RefreshRates()
            .Where(rate => MathF.Round(rate) is 72 or 80 or 90 or 96 or 100 or 120)
            .Order().DistinctBy(rate => MathF.Round(rate)).ToArray();
        selectedHz = 0;
        rateRejected = false;
        float saved = Array.Find(refreshRates, rate => MathF.Round(rate) == displayOptions.refreshHz);
        if (saved > 0)
        {
            rateRejected = !Platform.RequestRate(saved);
            if (!rateRejected) selectedHz = displayOptions.refreshHz;
        }
        if (EditingDisplay) Show(Page.Display);
    }

    void RefreshButtons()
    {
        Label("Refresh rate", -128, -149, 40, Pearl);
        rateLine = line;
        activeHz = (int)MathF.Round(Platform.CurrentRate());
        Label(RateStatus(), 143, -149, 34, rateRejected ? Coral : Aqua, 240);
        nextRateCheck = Time.unscaledTime + (rateRejected ? 2 : .2f);
        int count = refreshRates.Length + 1;
        int stride = Math.Min(158, 790 / count);
        for (int i = 0; i < count; ++i)
        {
            float rate = i == 0 ? 0 : refreshRates[i-1];
            int hz = (int)MathF.Round(rate);
            int x = (2 * i - count + 1) * stride / 2;
            Button(hz == 0 ? "Auto" : hz.ToString(), x, -230, stride - 12, () =>
            {
                rateRejected = !Platform.RequestRate(rate);
                if (rateRejected)
                {
                    Show(Page.Display);
                    return;
                }
                displayOptions.refreshHz = selectedHz = hz;
                SaveDisplay();
            }, hz == selectedHz, 82);
        }
    }

    string RateStatus() => rateRejected ? "Unavailable" : activeHz > 0 ? "Active  " + activeHz + " Hz" : "";

    internal void UpdateActiveRate()
    {
        // A successful request can take effect later. Respect runtime throttling.
        if (refreshRates.Length == 0 || Time.unscaledTime < nextRateCheck) return;
        nextRateCheck = Time.unscaledTime + .5f;
        int current = (int)MathF.Round(Platform.CurrentRate());
        if (current == activeHz && !rateRejected) return;
        rateRejected = false;
        activeHz = current;
        lines[rateLine].color = Aqua;
        lines[rateLine].text = RateStatus();
    }
}
