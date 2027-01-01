# Spec Delta

## Purpose

Treats the video files in one folder as the clips, so that what is in the folder and what the plugin shows are always the same thing.

## ADDED Requirements

### Requirement: One clips folder
The system SHALL use the video files directly inside one configured folder as its clips. Other files and subfolders MUST be ignored.

#### Scenario: Folder with mixed content
- **WHEN** the folder holds two video files, a text file and a subfolder with a video
- **THEN** exactly the two video files are clips

#### Scenario: No folder configured
- **WHEN** no folder has been chosen yet
- **THEN** no clip plays and films start normally

#### Scenario: Folder cannot be read
- **WHEN** the configured folder does not exist or cannot be read
- **THEN** films start normally and the settings pages name the folder and the problem

### Requirement: New files are picked up on their own
The system SHALL make a video file that was copied into the folder playable without a restart, a library scan or a manual step, within one minute.

#### Scenario: File copied into the folder
- **WHEN** a video file is copied into the folder and a film is started one minute later
- **THEN** the new clip can play and is listed on the settings pages

#### Scenario: File still being copied
- **WHEN** a file is still growing
- **THEN** it is not played until it has stopped changing

### Requirement: Clips stay out of the library
The system SHALL keep clips from appearing to users as titles of their own.

#### Scenario: User browses after a clip has played
- **WHEN** a user looks at the home screen, the libraries or the search after a clip has played
- **THEN** the clip is not listed there

### Requirement: Adding clips in the browser
The system SHALL let an administrator add one or more video files by choosing them or dropping them on the page. Files that are not videos MUST be refused.

#### Scenario: Large clip
- **WHEN** an administrator adds a video file of 500 MB
- **THEN** it is stored in the folder under its own name

#### Scenario: Name already taken
- **WHEN** the folder already holds a file of that name
- **THEN** the existing file is kept unchanged and the administrator is told that the name is taken

#### Scenario: Upload breaks off
- **WHEN** the connection is lost during the upload
- **THEN** no partial clip remains in the folder

#### Scenario: Name that points elsewhere
- **WHEN** a request names a file with a path such as `../other.mp4`
- **THEN** it is refused and nothing outside the folder is touched

### Requirement: Deleting clips
The system SHALL let an administrator delete a clip after confirming it. Deleting MUST remove the file and its rules.

#### Scenario: Confirmed
- **WHEN** an administrator deletes a clip and confirms
- **THEN** the file, its rules and its entry on all pages are gone

#### Scenario: Cancelled
- **WHEN** the administrator cancels the confirmation
- **THEN** nothing changes

### Requirement: Folder without write access
The system SHALL keep playing clips by their stored rules when the folder is read-only, and MUST say so on the settings pages.

#### Scenario: Saving a rule in a read-only folder
- **WHEN** an administrator changes a rule and the folder cannot be written to
- **THEN** the page says that the change was not saved and why, and shows the stored rules

### Requirement: Administrators only
The system SHALL allow only administrators to see or change the clips and their rules.

#### Scenario: Ordinary user
- **WHEN** a user who is not an administrator calls any settings function of the plugin
- **THEN** the request is refused
