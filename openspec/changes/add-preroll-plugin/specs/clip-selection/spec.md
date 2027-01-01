# Spec Delta

## Purpose

Decides which clip, if any, plays when somebody starts a film or an episode, so that the most specific clip wins and the others take turns.

## ADDED Requirements

### Requirement: One clip before a title
The system SHALL play at most one clip before a film or an episode, and none before anything else.

#### Scenario: Music
- **WHEN** a user starts a song
- **THEN** no clip plays

#### Scenario: Nothing to play
- **WHEN** there is no clip that may play
- **THEN** the title starts right away

### Requirement: The most specific clip wins
The system SHALL choose among clips with a title rule that covers the title. If there are none, it MUST choose among clips with a date rule for today, and if there are none of those either, among the everyday clips. Clips that are switched off never take part.

#### Scenario: Franchise clip at Christmas
- **WHEN** "The Batman" starts on 24 December, one clip is meant for the Batman franchise and another for December
- **THEN** the Batman clip plays

#### Scenario: Any other film at Christmas
- **WHEN** a film without a clip of its own starts on 24 December
- **THEN** the December clip plays, and no everyday clip

#### Scenario: Ordinary day
- **WHEN** no title rule and no date rule applies
- **THEN** one of the everyday clips plays

#### Scenario: Clip with both kinds of rules
- **WHEN** a clip has a date rule for October and the genre Horror, and a horror film starts in October
- **THEN** it competes with the other clips chosen for this film

### Requirement: Clips take turns
The system SHALL choose at random among the clips that are equally specific, where "normally" is twice as likely as "rarely", and "often" twice as likely as "normally".

#### Scenario: Two clips
- **WHEN** one everyday clip is set to often and the only other one to rarely
- **THEN** over many plays the first one plays about four times as often

### Requirement: Films only
The system SHALL let an administrator choose whether clips play before films and series, or before films only.

#### Scenario: Films only
- **WHEN** the setting is films only and an episode starts
- **THEN** no clip plays

### Requirement: A problem never stops the film
The system SHALL let the title start without a clip whenever choosing or preparing a clip fails.

#### Scenario: File vanished
- **WHEN** the only matching clip's file was removed a moment ago
- **THEN** the film starts without a clip
