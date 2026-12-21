# Windows packaging

On a Windows x64 machine with the Windows 10 or 11 SDK, run the following from the repository root.

```powershell
.\tests\Run.ps1
.\packaging\Build-MSIX.ps1
```

The script builds the desktop app, creates an unsigned local preview in **dist/msix**, unpacks it with MakeAppx and compares every staged file by SHA-256. The preview identity is for development. It is not reserved in the Store. Do not submit the preview file. The GitHub zip contains the desktop build and registration scripts only.

For a Store candidate, supply the values for this product from [Partner Center](https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details). Keep private account data and signing keys out of the repository.

```powershell
.\packaging\Build-Archives.ps1 -IdentityName $name -Publisher $publisher -PublisherDisplayName $display -DisplayName $reservedName
```

This tests the app, renders listing artwork for every language and builds one EXE for all three archives. It compares the EXE inside the MSIX with the desktop EXE, checks the Store identity, verifies every ZIP entry and writes SHA-256 files in **dist**. Run the same script without arguments for preview archives. Rebuild all archives together after source edits. Upload only the **Store.msix** package to Partner Center. The portable ZIP uses the same binary named LinkPicker.Portable.exe to select independent per-user settings and registration.

The package declares HTTP and HTTPS via uap3:Protocol and .html and .htm via uap3:FileTypeAssociation. It requests runFullTrust for a normal WPF desktop process. The first interactive launch after installation or upgrade from a links-only package opens the Windows defaults page once if needed. The user confirms with Set default. Do not run Register.ps1 or Unregister.ps1 for the MSIX edition.

Before submitting a release, review the [Microsoft Store checklist](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist). Test a signed build in a clean Windows environment. Check first launch, assignment of both protocols, one link from another app, selection between two profiles in a running browser, cancellation and removal. Run the Windows App Certification Kit and verify version and identity. The fourth version component must be zero.

## Artwork

Run **tools/Icons.ps1** to rebuild the Windows ICO and package PNGs from [the transparent LinkPicker logo](../assets/LinkPicker.png). If the master changes, check the padding in **tools/Icons.cs** and review the smallest icon at 16 px.

**tools/Artwork.ps1** draws the current chooser with sample labels and the icons of installed Chrome, Yandex Browser and Edge. It requires these three browsers. Review generated images before publishing. The scripts do not upload files.
