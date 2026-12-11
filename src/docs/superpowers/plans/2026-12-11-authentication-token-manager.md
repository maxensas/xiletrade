# Authentication token manager

The WPF developer manager will show stored OAuth and POESESSID credentials as masked rows in its Authentication tab. Each row has a Delete button. The token service publishes a notification after a successful change so the editor and taskbar can refresh while the app is running.

OAuth lifetimes use seconds. Existing OAuth entries keep their stored credentials and show “Expiry unavailable” until a fresh authorization provides a known expiry. Deleting the session cookie rebuilds the trade client and stops existing live searches. A pending live search must discard its result if the cookie changes before the search can connect.

## Implementation

- [x] Extend `TokenServiceTests` using the test service provider and a temporary storage directory per test. Exercise both deletion orders, retained credentials after reload, notification counts, OAuth expiry in seconds, and existing entries with unknown expiry.
- [x] Add `ITokenService.DeleteToken(bool useCustom)` and `TokensChangedMessage`. Update `TokenService` to synchronize disk and cache mutations, publish once after the update, and keep loading silent. Persist whether an OAuth expiry is known and keep the existing token files readable.
- [x] Add tests covering editor and taskbar refresh, trade-client reinitialization after cookie deletion, stopping a connected live search, and a cookie change during pending startup.
- [x] Update `EditorViewModel` and `TaskBarViewModel` to refresh on the UI thread using the token service’s cached state. Mask the entire value when it has eight characters or fewer. Bind the new WPF rows and add English resources for the labels and expiry text.
- [x] Rebuild the trade client and stop live searches after removing POESESSID through either editor command. Recheck the session credential before a pending live search registers a connection.
- [x] Select the trade client after the request passes the throttle and rebuild it even when the configured timeout is invalid. The regression test checks the cookie used by a queued request under both valid and invalid timeout settings.

## Verification

- [x] Run `dotnet test --project Xiletrade.Test\Xiletrade.Test.csproj --no-restore -p:SkipOozBuild=true --filter-not-namespace "Xiletrade.Test.Exploratory*" --verbosity minimal`. All 482 tests passed.
- [x] Run `dotnet build Xiletrade.UI.WPF\Xiletrade.UI.WPF.csproj --no-restore --verbosity minimal`. The build passed with the existing CS0162 warning in `ImageAssetExtension.cs`.
- [x] Load the compiled Authentication tab in a WPF window with synthetic values. Verify that visibility bindings respond to changes, OAuth alone shows expiry, and each Delete button passes the correct Boolean argument.
- [ ] In WPF, open Settings → General → Dev → Manager → Authentication. Receive an OAuth callback and use Send in Xiletrade Sync. Check that the rows update while the tab is open, both values are masked, and only OAuth has an expiry label. Delete each credential separately, restart, and verify that the remaining credential persists.
- [ ] With an active live search in a signed-in browser session, delete POESESSID and confirm the search closes. Start a new search and verify the missing-cookie message. CI covers WebSocket closure and the cookie container used by queued trade requests.
