Feature: Login

Background:
    Given I am on the provider portal homepage

Scenario: Homepage title
    Then the page title is "Manage entitlement funding for early years providers - GOV.UK"

@local-identity
Scenario: Log in page contents
    When I click to start
    Then the page title is "mock-oauth2-server | Just a mock login"
    And I can see the log in fields
    And I can see the sign in button

@local-identity @javascript-enabled
Scenario: Developer log in
    When I click to start
    When I enter the developer log in details
    And I click the sign in button
    Then I am signed in as the developer user

@local-identity @javascript-enabled
Scenario: Developer log out
    When I log in
    And I click the "Sign out" button
    Then I see the homepage

@deployed-identity
Scenario: Start now goes to DfE Sign-in
    When I click to start
    Then I am taken to DfE Sign-in
