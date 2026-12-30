# P1-06 · Audio endpoint refresh

At [2658d9f](https://github.com/Drewlized/Godview/commit/2658d9f991770f0f7b70881adc22c9ddad4e7811), Audio settings retain device-change notifications received during voice playback, speech processing or microphone capture. The endpoint list refreshes after the active check ends. Repeated notifications are coalesced, and the selected endpoint identity is preserved by the existing refresh logic.

Windows delivers hardware-change notifications through [WM_DEVICECHANGE](https://learn.microsoft.com/en-us/windows/win32/devio/wm-devicechange). The settings window already listens for this message.

The Release build passed with zero warnings and six isolated queue checks passed. These checks cover deferred, coalesced and subsequent notifications.

Real device arrival and removal during playback, capture and speech processing remain unverified. Test with USB and Bluetooth endpoints and confirm the displayed selection and availability after each check.
