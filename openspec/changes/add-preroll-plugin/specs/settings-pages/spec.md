# Spec Delta

## Purpose

Gives administrators pages that start from the clip, show at a glance when each one plays, and show the affected titles before a rule is added.

## ADDED Requirements

### Requirement: Reachable from the dashboard
The system SHALL offer its pages in Jellyfin's dashboard menu. They MUST be usable with the keyboard and on a phone-sized screen.

#### Scenario: Opening
- **WHEN** an administrator clicks the plugin's entry in the dashboard menu
- **THEN** the Overview opens

#### Scenario: Back button
- **WHEN** an administrator has opened a clip from the Overview and uses the browser's back button
- **THEN** the Overview is shown again

### Requirement: Choosing the folder
The system SHALL ask for the clips folder when none is set, and let an administrator change it later.

#### Scenario: First visit
- **WHEN** an administrator opens the plugin for the first time
- **THEN** the page asks for the folder and shows how many clips it found there before it is saved

### Requirement: Overview grouped by use
The Overview SHALL show every clip with a picture and its rules, grouped in this order: Any time, Calendar, Franchises, Titles, Genres, Studios, Tags, Off. A clip appears in every group it has a rule for, and empty groups are left out. It also says what plays today.

#### Scenario: Clip with two kinds of rules
- **WHEN** a clip has a date rule and a genre
- **THEN** it is shown under Calendar and under Genres

### Requirement: Clips page lists the files
The Clips page SHALL list all files in the folder with name, kinds of rules, length and size, and is where clips are added and deleted.

#### Scenario: Adding one clip
- **WHEN** one file has been added
- **THEN** the page of that clip opens

#### Scenario: Adding several clips
- **WHEN** several files have been added at once
- **THEN** the Clips page lists them

### Requirement: Page for one clip
The page of a clip SHALL play the clip and show its rules as a list in which each can be removed. It offers "Add titles" and "Add dates", the switch for on and off, how often it plays, and posters of every title its title rules cover.

#### Scenario: Adding dates
- **WHEN** the administrator clicks "Add dates"
- **THEN** Christmas, New Year, Easter, Halloween and own dates are offered, and the choice is added as a rule whose days can be changed

#### Scenario: Why a title is covered
- **WHEN** the administrator clicks a poster
- **THEN** the page shows which rule covers the title, its franchise, genres, studios and tags, and a button to leave it out

### Requirement: See titles before adding them
The page for adding titles SHALL list franchises, titles, genres, studios and tags on one side, with a search across all of them. Clicking an entry shows the posters of all titles it covers on the other side, and nothing is added until "Add" is clicked.

#### Scenario: Looking only
- **WHEN** the administrator clicks the genre Thriller and then goes back
- **THEN** the posters were shown and the clip's rules are unchanged

#### Scenario: Adding
- **WHEN** the administrator clicks "Add" for the genre shown
- **THEN** it becomes a rule of the clip and the button changes to "Remove"

#### Scenario: Searching
- **WHEN** the administrator types "fast"
- **THEN** matching entries of every kind are listed, including "Anything with "fast" in the title", and no rule is added

### Requirement: Independent scrolling
On the page for adding titles, the list and the posters SHALL scroll independently while the page itself stays still. The name of the entry and its button remain visible.

#### Scenario: Long list of posters
- **WHEN** the administrator scrolls through the posters of a tag with 40 titles
- **THEN** the list keeps its position and "Add" stays visible

### Requirement: Calendar
The Calendar SHALL show the current year with a bar for each period a clip plays, name the clips that are meant for titles on any day, and answer which clip plays if a chosen title starts on a chosen day. The answer MUST follow the same rules as playback.

#### Scenario: Asking
- **WHEN** the administrator asks for "The Batman" on 24 December
- **THEN** the page names the clips that could play and why

### Requirement: Changes are saved at once and can be undone
The system SHALL save every change to a rule or a clip's settings immediately, confirm it, and offer to undo the latest one.

#### Scenario: Undo
- **WHEN** a genre has been removed and the administrator clicks "Undo"
- **THEN** the genre is a rule of the clip again

#### Scenario: Saving fails
- **WHEN** a change cannot be stored
- **THEN** the page says so and shows the rules as they are stored
