# Spec Delta

## Purpose

Describes when a clip plays through rules that belong to the clip: dates that return every year, and the titles it is meant for.

## ADDED Requirements

### Requirement: Rules belong to a clip
The system SHALL let every clip have any number of rules, and a rule applies to exactly one clip. A clip with rules is meant for the moments when at least one of them applies; a clip without rules is an everyday clip.

#### Scenario: Either rule is enough
- **WHEN** a clip has the rules "24 October to 1 November" and "genre Horror", and a horror film starts in May
- **THEN** the clip applies

#### Scenario: Last rule removed
- **WHEN** the last rule of a clip is removed
- **THEN** the clip is an everyday clip

### Requirement: Switching a clip off
The system SHALL let an administrator switch a clip off and on again without losing its rules.

#### Scenario: Off and on
- **WHEN** a clip with two rules is switched off and later on
- **THEN** it does not play while it is off, and has the same two rules afterwards

### Requirement: Dates that return every year
The system SHALL offer rules with a first and a last day, each a day and a month. Both days MUST be included in full, and the rule applies every year. Days are those of the server's time zone.

#### Scenario: Across New Year
- **WHEN** the rule runs from 30 December to 7 January
- **THEN** it applies on 31 December and on 3 January of every year, and not on 8 January

#### Scenario: Last day
- **WHEN** the rule ends on 26 December and a film starts that day at 23:00
- **THEN** the rule applies

#### Scenario: 29 February in a short year
- **WHEN** the rule ends on 29 February and the year has no such day
- **THEN** 28 February is its last day

### Requirement: Dates around Easter
The system SHALL offer rules that run from a number of days before to a number of days after Easter Sunday, calculated for each year.

#### Scenario: Easter 2027
- **WHEN** the rule runs from 14 days before to 1 day after Easter, and Easter Sunday is 28 March 2027
- **THEN** it applies from 14 to 29 March 2027

### Requirement: Rules for titles
The system SHALL offer rules for a franchise, a genre, a studio, a tag, a single film or series, and words in the title. They use the metadata Jellyfin already holds, and also cover matching titles that are added later.

#### Scenario: Franchise
- **WHEN** a clip has the franchise "The Fast and the Furious" and "Fast & Furious Presents: Hobbs & Shaw" belongs to it
- **THEN** the rule covers that film, although its title differs

#### Scenario: Title added later
- **WHEN** a clip has the genre Horror and a new horror film is added to the library
- **THEN** the rule covers it without any change

#### Scenario: Episode
- **WHEN** an episode starts and its series has a genre the clip has
- **THEN** the rule covers the episode

#### Scenario: Upper and lower case
- **WHEN** the rule has the tag "horror" and a title is tagged "Horror"
- **THEN** the rule covers the title

### Requirement: Words in the title match whole words
The system SHALL match a rule with words against the title and the original title, as whole words in the given order, without regard to case, accents or punctuation.

#### Scenario: Part of a word
- **WHEN** the rule has the word "Fast" and the title is "Breakfast Club"
- **THEN** the rule does not cover it

### Requirement: Leaving titles out
The system SHALL let an administrator leave single titles out of a clip's title rules, and put them back. This has no effect on the clip's date rules.

#### Scenario: Left out
- **WHEN** a clip has the genre Horror with "Insidious" left out
- **THEN** its title rules cover every other horror film, but not "Insidious"

### Requirement: Chosen titles survive changes in the library
The system SHALL recognise a single title, a title left out and a franchise again after the library has been rebuilt or the files have been moved, as long as the title has the same identity at a metadata provider.

#### Scenario: Film moved to another folder
- **WHEN** a clip is meant for "The Batman" and the film's file is moved and scanned again
- **THEN** the rule still covers it

### Requirement: How often a clip plays
The system SHALL let an administrator set for each clip whether it plays rarely, normally or often compared to the clips it takes turns with. New clips start with normally.

#### Scenario: New clip
- **WHEN** a clip is added
- **THEN** it is set to normally

### Requirement: Rules are stored with the clips
The system SHALL store all rules in one human-readable file in the clips folder, keyed by file name. Changes made to that file by hand MUST take effect without a restart, within one minute.

#### Scenario: Folder moved to another server
- **WHEN** the folder is copied to another Jellyfin server with the plugin and chosen there
- **THEN** all clips have the rules they had before

#### Scenario: Clip file missing for a while
- **WHEN** a clip's file disappears without being deleted in the plugin and returns later under the same name
- **THEN** it has its rules again

### Requirement: A damaged rules file is never overwritten
The system SHALL refuse to save while the rules file cannot be read, and MUST keep using the rules it last read.

#### Scenario: Typing error in the file
- **WHEN** the file was edited by hand and is no longer valid
- **THEN** the settings pages say where the error is, nothing is saved over the file, and the last valid rules keep applying

#### Scenario: Damaged at the start
- **WHEN** Jellyfin starts and the file is not valid
- **THEN** no clip plays until the file is valid again
