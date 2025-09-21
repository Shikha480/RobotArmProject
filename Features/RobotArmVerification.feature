Feature: Robot arm system generates output from input
  The system reads the input file and generates an output file with actual visited points.

  Scenario Outline: Verify system’s generated output
    Given input file "<input>"
    And the system should generate output file at "<output>"
    When system verify and write results to "<results>"
    Then the results file should contain Expected, Actual, and PASS/FAIL

    Examples:
      | input                             | output                             | results           |
      | system_input_file.1630412935.txt  | system_ouput_file.1630412935.txt   | test_results.txt  |