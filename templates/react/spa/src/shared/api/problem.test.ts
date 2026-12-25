import { describe, expect, it } from "vitest";
import { problemOf } from "./problem";

function refused(answer: { status: number; info?: unknown }) {
  return Object.assign(new Error("Refused"), answer);
}

describe("problemOf", () => {
  it("reads the status and the code of the problem", () => {
    const error = refused({ status: 409, info: { status: 409, title: "Conflict", detail: "It was shipped.", code: "Orders.AlreadyShipped" } });

    const problem = problemOf(error);

    expect(problem).toEqual({ status: 409, title: "Conflict", detail: "It was shipped.", code: "Orders.AlreadyShipped" });
  });

  it("reads which fields are wrong", () => {
    const errors = [{ code: "NotEmptyValidator", description: "Write a name.", property: "CustomerName" }];
    const error = refused({ status: 400, info: { code: "Validation.Failed", errors } });

    const problem = problemOf(error);

    expect(problem).toEqual({ status: 400, code: "Validation.Failed", errors });
  });

  it("keeps the code when another field has a shape it does not know", () => {
    const error = refused({ status: 400, info: { code: "Orders.Invalid", errors: { CustomerName: ["Write a name."] } } });

    const problem = problemOf(error);

    expect(problem).toEqual({ status: 400, code: "Orders.Invalid" });
  });

  it("keeps the status when the answer is not a problem, such as a page of a proxy", () => {
    // The generated client leaves out what it could not read.
    const error = refused({ status: 502 });

    const problem = problemOf(error);

    expect(problem).toEqual({ status: 502 });
  });

  it("is undefined for an error that is not an answer of the API", () => {
    const error = new TypeError("Failed to fetch");

    const problem = problemOf(error);

    expect(problem).toBeUndefined();
  });
});
