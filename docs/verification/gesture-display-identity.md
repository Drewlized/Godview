# P1-04 · Hand-control display selection

At [f85daa5](https://github.com/Drewlized/Godview/commit/f85daa5f53f157cd668d484df6a47678fceb4db1), hand control binds the selected display to its Windows device name. The display list uses a consistent order for horizontal and vertical arrangements. A changed layout pauses control and requires the user to review the selection before restarting.

Existing index-based preferences are migrated using the current display list. Windows logical display names may be reassigned by the OS, so check the selected monitor after changing hardware.

The Release build passed with zero warnings and seven isolated display-layout checks passed. These cover negative origins, stacked displays, removal, replacement and geometry changes.

Physical camera tracking and monitor disconnect/reconnect trials remain open. Verify that control pauses during each change and resumes only after an explicit restart.
